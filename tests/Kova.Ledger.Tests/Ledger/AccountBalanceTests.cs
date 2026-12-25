using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Workflows.Ledger;

namespace Kova.Ledger.Tests.Ledger;

[Collection(nameof(SharedDatabase))]
public class AccountBalanceTests(DatabaseFixture database)
{
    [Fact]
    public async Task An_account_with_no_ledger_lines_has_a_balance_of_zero()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        long balanceInCents = await GetBalanceInCentsAsync(context, customerAccount.Id);

        Assert.Equal(0, balanceInCents);
    }

    [Fact]
    public async Task A_customer_account_balance_is_its_credits_minus_its_debits()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        await LedgerTestData.DebitBankAndCreditCustomerAsync(context, customerAccount, amountInCents: 5000);
        await LedgerTestData.DebitCustomerAndCreditBankAsync(context, customerAccount, amountInCents: 2000);

        long balanceInCents = await GetBalanceInCentsAsync(context, customerAccount.Id);

        Assert.Equal(3000, balanceInCents);
    }

    [Fact]
    public async Task The_banks_own_account_balance_is_its_debits_minus_its_credits()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        long balanceBeforeInCents = await GetBalanceInCentsAsync(context, LedgerTestData.BankAccountId);
        await LedgerTestData.DebitBankAndCreditCustomerAsync(context, customerAccount, amountInCents: 5000);
        await LedgerTestData.DebitCustomerAndCreditBankAsync(context, customerAccount, amountInCents: 2000);

        long balanceAfterInCents = await GetBalanceInCentsAsync(context, LedgerTestData.BankAccountId);

        Assert.Equal(3000, balanceAfterInCents - balanceBeforeInCents);
    }

    [Fact]
    public async Task The_balance_of_an_account_that_does_not_exist_cannot_be_read()
    {
        await using KovaDbContext context = database.CreateContext();
        int accountIdThatDoesNotExist = int.MaxValue;

        await Assert.ThrowsAsync<InvalidOperationException>(() => GetBalanceInCentsAsync(context, accountIdThatDoesNotExist));
    }

    private static async Task<long> GetBalanceInCentsAsync(KovaDbContext context, int accountId)
    {
        LedgerWorkflow workflow = LedgerTestData.CreateWorkflow(context);
        GetBalanceResult result = await workflow.GetBalanceAsync(new GetBalanceQuery { AccountId = accountId });

        return result.BalanceInCents;
    }
}
