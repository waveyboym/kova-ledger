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
        await _accountService.EnsureAccountExistsAsync(new GetAccountQuery { AccountId = input.CreditAccountId });
        await _accountService.EnsureNotBanksOwnAccountAsync(new GetAccountQuery { AccountId = input.CreditAccountId });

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

        CreateTransactionResult transactionResult = await _transactionService.CreateAsync(createTransactionInput);

        PostLedgerCommand postLedgerInput = new()
        {
            TransactionId = transactionResult.TransactionId,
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
            TransactionId = transactionResult.TransactionId
        };
    }

    public async Task<CreateTransferResult> TransferAsync(CreateTransferCommand input)
    {
        await _accountService.EnsureAccountExistsAsync(new GetAccountQuery { AccountId = input.CreditAccountId });
        await _accountService.EnsureAccountExistsAsync(new GetAccountQuery { AccountId = input.DebitAccountId });

        await _accountService.EnsureNotBanksOwnAccountAsync(new GetAccountQuery { AccountId = input.CreditAccountId });
        await _accountService.EnsureNotBanksOwnAccountAsync(new GetAccountQuery { AccountId = input.DebitAccountId });

        await using IDatabaseTransaction databaseTransaction = await _databaseTransactions.BeginAsync();

        await _accountLockService.AcquireAsync([input.DebitAccountId, input.CreditAccountId]);

        await _ledgerLineService.EnsureBalanceCoversAmountAsync(new EnsureBalanceCoversAmountCommand { AccountId = input.DebitAccountId, AmountInCents = input.AmountInCents });

        GetAccountResult customerAccount = await _accountService.GetAsync(new GetAccountQuery { AccountId = input.DebitAccountId });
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

        CreateTransactionResult transactionResult = await _transactionService.CreateAsync(createTransactionInput);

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
}
