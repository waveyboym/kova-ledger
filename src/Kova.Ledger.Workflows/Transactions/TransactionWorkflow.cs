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
            Status = TransactionStatus.Settled,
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
            GetTransactionCommand getTransactionInput = new()
            {
                IdempotencyKey = input.IdempotencyKey
            };
            GetTransactionResult getTransactionResult = await _transactionService.GetAsync(getTransactionInput) ?? throw new InvalidOperationException("Transaction does not exist and exists at the same time");
            EnsureTransactionIsValid(getTransactionResult.AmountInCents, input.AmountInCents, getTransactionResult.DestinationAccountId, input.CreditAccountId, getTransactionResult.SourceAccountId, bankAccount.AccountId);

            return new CreateDepositResult
            {
                TransactionId = getTransactionResult.TransactionId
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
            Status = TransactionStatus.Settled,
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
            GetTransactionCommand getTransactionInput = new()
            {
                IdempotencyKey = input.IdempotencyKey
            };
            GetTransactionResult getTransactionResult = await _transactionService.GetAsync(getTransactionInput) ?? throw new InvalidOperationException("Transaction does not exist and exists at the same time");
            EnsureTransactionIsValid(getTransactionResult.AmountInCents, input.AmountInCents, getTransactionResult.DestinationAccountId, input.CreditAccountId, getTransactionResult.SourceAccountId, input.DebitAccountId);

            return new CreateTransferResult
            {
                TransactionId = getTransactionResult.TransactionId
            };
        }

        await _ledgerLineService.EnsureBalanceCoversAmountAsync(new EnsureBalanceCoversAmountCommand { AccountId = input.DebitAccountId, AmountInCents = input.AmountInCents });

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

        await databaseTransaction.CommitAsync();

        return new CreateTransferResult
        {
            TransactionId = transactionResult.TransactionId
        };
    }

    private static void EnsureTransactionIsValid(long amountInCents, long inputAmountInCents, int destinationAccountId, int inputCreditAccountId, int sourceAccountId, int inputDebitAccountId)
    {
        if (amountInCents != inputAmountInCents || destinationAccountId != inputCreditAccountId || sourceAccountId != inputDebitAccountId)
        {
            throw new InvalidOperationException("Cannot repeat a different transaction with an existing idempotency key");
        }
    }
}
