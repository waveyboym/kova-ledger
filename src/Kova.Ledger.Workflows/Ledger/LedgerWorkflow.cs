using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Services;
using Kova.Ledger.Contracts.Common;
using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Services;
using Kova.Ledger.Contracts.Ledger.Workflows;

namespace Kova.Ledger.Workflows.Ledger;

public class LedgerWorkflow(
    IJournalEntryService journalEntryService,
    ILedgerLineService ledgerLineService,
    IAccountService accountService,
    IDatabaseTransactionStarter databaseTransactions) : ILedgerWorkflow
{
    private readonly IJournalEntryService _journalEntryService = journalEntryService;
    private readonly ILedgerLineService _ledgerLineService = ledgerLineService;
    private readonly IAccountService _accountService = accountService;
    private readonly IDatabaseTransactionStarter _databaseTransactions = databaseTransactions;
    public async Task<PostLedgerResult> PostLedgerAsync(PostLedgerCommand input)
    {
        await _accountService.EnsureAccountExistsAsync(new GetAccountCommand { AccountId = input.SourceAccountId });
        await _accountService.EnsureAccountExistsAsync(new GetAccountCommand { AccountId = input.DestinationAccountId });

        await using IDatabaseTransaction databaseTransaction = await _databaseTransactions.BeginAsync();

        CreateJournalCommand createJournalInput = new()
        {
            TransactionId = input.TransactionId,
            Description = input.Description,
            PostedAt = DateTime.UtcNow,
            CreatedBy = input.CreatedBy,
        };
        CreateJournalResult createJournalResult = await _journalEntryService.CreateAsync(createJournalInput);

        List<CreateLedgerLineCommand> lines =
        [
            new() { JournalEntryId = createJournalResult.Id, AccountId = input.SourceAccountId, AmountInCents = input.AmountInCents, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Debit },
            new() { JournalEntryId = createJournalResult.Id, AccountId = input.DestinationAccountId, AmountInCents = input.AmountInCents, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Credit },
        ];
        CreateLedgerLineResult createLineResult = await _ledgerLineService.CreateManyAsync(lines);

        await databaseTransaction.CommitAsync();

        return new PostLedgerResult
        {
            JournalId = createJournalResult.Id,
            Ids = createLineResult.Ids,
        };
    }

    public async Task<GetBalanceResult> GetBalanceAsync(GetBalanceQuery input)
    {
        GetAccountResult account = await _accountService.GetAsync(new GetAccountCommand { AccountId = input.AccountId });
        bool isBankAccount = account.CustomerId is null;

        if (isBankAccount)
        {
            return await _ledgerLineService.GetBankAccountBalanceAsync(input);
        }

        return await _ledgerLineService.GetCustomerAccountBalanceAsync(input);
    }
}
