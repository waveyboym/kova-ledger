using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Services;
using Kova.Ledger.Contracts.Common;
using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Services;
using Kova.Ledger.Contracts.Ledger.Workflows;
using Kova.Ledger.Contracts.Transactions.Enums;
using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Contracts.Transactions.Services;
using Kova.Ledger.Contracts.Transactions.Workflows;

namespace Kova.Ledger.Workflows.Transactions;

public class TransactionWorkflow(
    ILedgerLineService ledgerLineService,
    ILedgerWorkflow ledgerWorkflow,
    ITransactionService transactionService,
    IAccountService accountService,
    IAccountLockService accountLockService,
    IDatabaseTransactionStarter databaseTransactions) : ITransactionWorkflow
{
    private readonly ILedgerLineService _ledgerLineService = ledgerLineService;
    private readonly ILedgerWorkflow _ledgerWorkflow = ledgerWorkflow;
    private readonly ITransactionService _transactionService = transactionService;
    private readonly IAccountService _accountService = accountService;
    private readonly IAccountLockService _accountLockService = accountLockService;
    private readonly IDatabaseTransactionStarter _databaseTransactions = databaseTransactions;

    public async Task<CreateDepositResult> DepositAsync(CreateDepositCommand input)
    {
        await _accountService.EnsureAccountExistsAsync(new GetAccountCommand { AccountId = input.CreditAccountId });
        await _accountService.EnsureNotBanksOwnAccountAsync(new GetAccountCommand { AccountId = input.CreditAccountId });

        await using IDatabaseTransaction databaseTransaction = await _databaseTransactions.BeginAsync();

        GetAccountResult bankAccount = await _accountService.GetBanksOwnAccountAsync();

        CreateTransactionCommand createTransactionInput = new()
        {
            Type = TransactionType.Deposit,
            Status = TransactionStatus.Initiated,
            CustomerId = input.CustomerId,
            SourceAccountId = bankAccount.AccountId,
            DestinationAccountId = input.CreditAccountId,
            AmountInCents = input.AmountInCents,
            IdempotencyKey = input.IdempotencyKey,
            Description = input.Description
        };

        CreateTransactionResult? createTransactionResult = await _transactionService.CreateAsync(createTransactionInput);

        if (createTransactionResult == null)
        {
            GetTransactionResult originalTransaction = await _transactionService.GetAsync(new GetTransactionCommand { IdempotencyKey = input.IdempotencyKey });
            _transactionService.EnsureRepeatMatchesOriginal(createTransactionInput, originalTransaction);

            return new CreateDepositResult
            {
                TransactionId = originalTransaction.TransactionId
            };
        }

        PostLedgerCommand postLedgerInput = new()
        {
            TransactionId = createTransactionResult.TransactionId,
            AmountInCents = input.AmountInCents,
            CreatedBy = input.CustomerId,
            SourceAccountId = bankAccount.AccountId,
            DestinationAccountId = input.CreditAccountId,
            Description = input.Description,
        };

        await _ledgerWorkflow.PostLedgerAsync(postLedgerInput);
        await _transactionService.SettleTransactionAsync(new SettleTransactionCommand { IdempotencyKey = input.IdempotencyKey });

        await databaseTransaction.CommitAsync();

        return new CreateDepositResult
        {
            TransactionId = createTransactionResult.TransactionId
        };
    }

    public async Task<CreateTransferResult> TransferAsync(CreateTransferCommand input)
    {
        await _accountService.EnsureAccountExistsAsync(new GetAccountCommand { AccountId = input.CreditAccountId });
        await _accountService.EnsureAccountExistsAsync(new GetAccountCommand { AccountId = input.DebitAccountId });

        await _accountService.EnsureNotBanksOwnAccountAsync(new GetAccountCommand { AccountId = input.CreditAccountId });
        await _accountService.EnsureNotBanksOwnAccountAsync(new GetAccountCommand { AccountId = input.DebitAccountId });

        await using IDatabaseTransaction databaseTransaction = await _databaseTransactions.BeginAsync();

        await _accountLockService.AcquireAsync([input.DebitAccountId, input.CreditAccountId]);

        GetAccountResult customerAccount = await _accountService.GetAsync(new GetAccountCommand { AccountId = input.DebitAccountId });
        int customerId = customerAccount.CustomerId ?? throw new ArgumentException("Account must belong to a customer");

        CreateTransactionCommand createTransactionInput = new()
        {
            Type = TransactionType.TransferInternal,
            Status = TransactionStatus.Initiated,
            CustomerId = customerId,
            SourceAccountId = input.DebitAccountId,
            DestinationAccountId = input.CreditAccountId,
            AmountInCents = input.AmountInCents,
            IdempotencyKey = input.IdempotencyKey,
            Description = input.Description
        };

        CreateTransactionResult? transactionResult = await _transactionService.CreateAsync(createTransactionInput);

        if (transactionResult == null)
        {
            GetTransactionResult originalTransaction = await _transactionService.GetAsync(new GetTransactionCommand { IdempotencyKey = input.IdempotencyKey });
            _transactionService.EnsureRepeatMatchesOriginal(createTransactionInput, originalTransaction);
            _transactionService.EnsureTransactionHasNotPreviouslyFailed(originalTransaction);

            return new CreateTransferResult
            {
                TransactionId = originalTransaction.TransactionId
            };
        }

        bool hasBalance = await _ledgerLineService.HasBalanceAsync(new HasBalanceCommand { AccountId = input.DebitAccountId, AmountInCents = input.AmountInCents });

        if (!hasBalance)
        {
            await _transactionService.FailTransactionAsync(new FailTransactionCommand { IdempotencyKey = input.IdempotencyKey, FailureReason = "insufficient funds" });
            await databaseTransaction.CommitAsync();
            throw new InvalidOperationException("Transaction failed due to insufficient funds");
        }

        PostLedgerCommand postLedgerInput = new()
        {
            TransactionId = transactionResult.TransactionId,
            AmountInCents = input.AmountInCents,
            CreatedBy = customerId,
            SourceAccountId = input.DebitAccountId,
            DestinationAccountId = input.CreditAccountId,
            Description = input.Description,
        };

        await _ledgerWorkflow.PostLedgerAsync(postLedgerInput);
        await _transactionService.SettleTransactionAsync(new SettleTransactionCommand { IdempotencyKey = input.IdempotencyKey });

        await databaseTransaction.CommitAsync();

        return new CreateTransferResult
        {
            TransactionId = transactionResult.TransactionId
        };
    }

    public async Task<CreateReversalResult> ReverseAsync(CreateReversalCommand input)
    {
        GetTransactionResult originalTransaction = await _transactionService.GetByIdAsync(input.ReversesTransactionId);

        _transactionService.EnsureTransactionHasSettled(originalTransaction);
        _transactionService.EnsureTransactionIsTransfer(originalTransaction);

        await using IDatabaseTransaction databaseTransaction = await _databaseTransactions.BeginAsync();

        await _accountLockService.AcquireAsync([originalTransaction.SourceAccountId, originalTransaction.DestinationAccountId]);

        CreateTransactionCommand createTransactionInput = new()
        {
            Type = TransactionType.Reversal,
            Status = TransactionStatus.Initiated,
            CustomerId = originalTransaction.InitiatedBy,
            SourceAccountId = originalTransaction.DestinationAccountId,
            DestinationAccountId = originalTransaction.SourceAccountId,
            AmountInCents = originalTransaction.AmountInCents,
            IdempotencyKey = input.IdempotencyKey,
            Description = input.Description,
            ReversesTransactionId = originalTransaction.TransactionId
        };

        CreateTransactionResult? transactionResult = await _transactionService.CreateAsync(createTransactionInput);

        if (transactionResult == null)
        {
            GetTransactionResult originalReversalTransaction = await _transactionService.GetAsync(new GetTransactionCommand { IdempotencyKey = input.IdempotencyKey });
            _transactionService.EnsureRepeatMatchesOriginal(createTransactionInput, originalReversalTransaction);
            _transactionService.EnsureTransactionHasNotPreviouslyFailed(originalReversalTransaction);
            _transactionService.EnsureReversingSameTransaction(originalTransaction, originalReversalTransaction);

            return new CreateReversalResult
            {
                TransactionId = originalReversalTransaction.TransactionId
            };
        }

        await _transactionService.EnsureTransactionHasNotAlreadyReversedAsync(originalTransaction);

        bool hasBalance = await _ledgerLineService.HasBalanceAsync(new HasBalanceCommand { AccountId = originalTransaction.DestinationAccountId, AmountInCents = originalTransaction.AmountInCents });

        if (!hasBalance)
        {
            await _transactionService.FailTransactionAsync(new FailTransactionCommand { IdempotencyKey = input.IdempotencyKey, FailureReason = "insufficient funds" });
            await databaseTransaction.CommitAsync();
            throw new InvalidOperationException("Transaction failed due to insufficient funds");
        }

        PostLedgerCommand postLedgerInput = new()
        {
            TransactionId = transactionResult.TransactionId,
            AmountInCents = originalTransaction.AmountInCents,
            CreatedBy = originalTransaction.InitiatedBy,
            SourceAccountId = originalTransaction.DestinationAccountId,
            DestinationAccountId = originalTransaction.SourceAccountId,
            Description = input.Description,
        };

        await _ledgerWorkflow.PostLedgerAsync(postLedgerInput);
        await _transactionService.SettleTransactionAsync(new SettleTransactionCommand { IdempotencyKey = input.IdempotencyKey });

        await databaseTransaction.CommitAsync();

        return new CreateReversalResult
        {
            TransactionId = transactionResult.TransactionId
        };
    }
}
