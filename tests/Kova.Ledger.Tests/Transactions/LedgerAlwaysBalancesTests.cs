using CsCheck;
using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Ledger;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Kova.Ledger.Workflows.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class LedgerAlwaysBalancesTests(DatabaseFixture database)
{
    private const int AccountCount = 3;
    private const int SequenceCount = 50;
    private const int LongestSequence = 25;

    [Fact]
    public async Task Random_sequences_of_deposits_transfers_and_reversals_leave_the_ledger_balanced()
    {
        Outcomes outcomes = new();

        await AnyOperation().List[1, LongestSequence].SampleAsync(
            operations => RunSequenceAsync(operations, outcomes),
            iter: SequenceCount,
            threads: 1,
            print: operations => string.Join(Environment.NewLine, operations));

        Assert.True(outcomes.Deposits > 0, "No sequence made a deposit.");
        Assert.True(outcomes.SettledTransfers > 0, "No sequence settled a transfer.");
        Assert.True(outcomes.RefusedTransfers > 0, "No sequence had a transfer refused.");
        Assert.True(outcomes.SettledReversals > 0, "No sequence settled a reversal.");
        Assert.True(outcomes.RefusedReversals > 0, "No sequence had a reversal refused.");
    }

    private static Gen<Operation> AnyOperation()
    {
        Gen<int> anyAccount = Gen.Int[0, AccountCount - 1];
        Gen<int> stepToAnotherAccount = Gen.Int[1, AccountCount - 1];

        return Gen.Frequency<Operation>(
            (2, Gen.Select(anyAccount, Gen.Long[1, 5000], (account, amountInCents) => (Operation)new Deposit(account, amountInCents))),
            (4, Gen.Select(anyAccount, stepToAnotherAccount, Gen.Long[1, 3000], (from, step, amountInCents) => (Operation)new Transfer(from, (from + step) % AccountCount, amountInCents))),
            (3, Gen.Int[0, 999].Select(pick => (Operation)new Reverse(pick))));
    }

    private async Task RunSequenceAsync(List<Operation> operations, Outcomes outcomes)
    {
        await using KovaDbContext setupContext = database.CreateContext();
        LedgerTotals totalsBefore = await GetLedgerTotalsAsync(setupContext);
        List<Account> accounts = [];
        for (int number = 0; number < AccountCount; number++)
        {
            accounts.Add(await LedgerTestData.SaveCustomerAccountAsync(setupContext));
        }

        LedgerModel model = new(accounts);

        for (int position = 0; position < operations.Count; position++)
        {
            switch (operations[position])
            {
                case Deposit deposit:
                    await DepositAsync(deposit, model, outcomes);
                    break;
                case Transfer transfer:
                    await TransferAsync(position, transfer, model, outcomes);
                    break;
                case Reverse reverse:
                    await ReverseAsync(position, reverse, model, outcomes);
                    break;
                default:
                    throw new NotSupportedException($"Unknown operation {operations[position]}");
            }
        }

        await using KovaDbContext freshContext = database.CreateContext();
        LedgerTotals totalsAfter = await GetLedgerTotalsAsync(freshContext);
        long[] balances = new long[AccountCount];
        for (int number = 0; number < AccountCount; number++)
        {
            balances[number] = await LedgerTestData.GetBalanceInCentsAsync(freshContext, accounts[number].Id);
        }

        Assert.Equal(totalsAfter.Debits - totalsBefore.Debits, totalsAfter.Credits - totalsBefore.Credits);
        Assert.Equal(totalsAfter.BankBalance - totalsBefore.BankBalance, balances.Sum());
        Assert.Equal(model.Balances, balances);
    }

    private async Task DepositAsync(Deposit deposit, LedgerModel model, Outcomes outcomes)
    {
        Account account = model.Accounts[deposit.Account];
        CreateDepositCommand command = new()
        {
            CustomerId = account.CustomerId!.Value,
            CreditAccountId = account.Id,
            AmountInCents = deposit.AmountInCents,
            Description = "Random deposit",
            IdempotencyKey = Guid.NewGuid()
        };

        await using KovaDbContext requestContext = database.CreateContext();
        await TransactionTestData.CreateWorkflow(requestContext).DepositAsync(command);

        model.Balances[deposit.Account] += deposit.AmountInCents;
        outcomes.Deposits++;
    }

    private async Task TransferAsync(int position, Transfer transfer, LedgerModel model, Outcomes outcomes)
    {
        CreateTransferCommand command = new()
        {
            DebitAccountId = model.Accounts[transfer.From].Id,
            CreditAccountId = model.Accounts[transfer.To].Id,
            AmountInCents = transfer.AmountInCents,
            Description = "Random transfer",
            IdempotencyKey = Guid.NewGuid()
        };
        bool shouldSettle = model.Balances[transfer.From] >= transfer.AmountInCents;

        bool settled = await RunOrBeRefusedAsync(workflow => workflow.TransferAsync(command));

        AssertOutcome(position, transfer, shouldSettle, settled);
        int transactionId = await GetTransactionIdWithKeyAsync(command.IdempotencyKey);
        model.Transfers.Add(new AttemptedTransfer(transactionId, transfer.From, transfer.To, transfer.AmountInCents, settled));
        if (settled)
        {
            model.Balances[transfer.From] -= transfer.AmountInCents;
            model.Balances[transfer.To] += transfer.AmountInCents;
            outcomes.SettledTransfers++;
        }
        else
        {
            outcomes.RefusedTransfers++;
        }
    }

    private async Task ReverseAsync(int position, Reverse reverse, LedgerModel model, Outcomes outcomes)
    {
        if (model.Transfers.Count == 0)
        {
            return;
        }

        AttemptedTransfer transfer = model.Transfers[reverse.Pick % model.Transfers.Count];
        CreateReversalCommand command = new()
        {
            ReversesTransactionId = transfer.TransactionId,
            Description = "Random reversal",
            IdempotencyKey = Guid.NewGuid()
        };
        bool shouldSettle = transfer.Settled && !transfer.Reversed && model.Balances[transfer.To] >= transfer.AmountInCents;

        bool settled = await RunOrBeRefusedAsync(workflow => workflow.ReverseAsync(command));

        AssertOutcome(position, reverse, shouldSettle, settled);
        if (settled)
        {
            model.Balances[transfer.To] -= transfer.AmountInCents;
            model.Balances[transfer.From] += transfer.AmountInCents;
            transfer.Reversed = true;
            outcomes.SettledReversals++;
        }
        else
        {
            outcomes.RefusedReversals++;
        }
    }

    private async Task<bool> RunOrBeRefusedAsync(Func<TransactionWorkflow, Task> request)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        try
        {
            await request(TransactionTestData.CreateWorkflow(requestContext));

            return true;
        }
        catch (Exception refusal) when (refusal is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static void AssertOutcome(int position, Operation operation, bool shouldSettle, bool settled)
    {
        if (settled != shouldSettle)
        {
            Assert.Fail($"Operation {position}, {operation}, {(settled ? "settled" : "was refused")} but should have {(shouldSettle ? "settled" : "been refused")}.");
        }
    }

    private async Task<int> GetTransactionIdWithKeyAsync(Guid idempotencyKey)
    {
        await using KovaDbContext context = database.CreateContext();

        return await context.Transactions
            .Where(transaction => transaction.IdempotencyKey == idempotencyKey)
            .Select(transaction => transaction.Id)
            .SingleAsync();
    }

    private static async Task<LedgerTotals> GetLedgerTotalsAsync(KovaDbContext context)
    {
        long debits = await context.LedgerLines
            .Where(line => line.Direction == LedgerLineDirection.Debit)
            .SumAsync(line => line.AmountInCents);
        long credits = await context.LedgerLines
            .Where(line => line.Direction == LedgerLineDirection.Credit)
            .SumAsync(line => line.AmountInCents);
        long bankBalance = await LedgerTestData.GetBalanceInCentsAsync(context, LedgerTestData.BankAccountId);

        return new LedgerTotals(debits, credits, bankBalance);
    }

    private abstract record Operation;

    private sealed record Deposit(int Account, long AmountInCents) : Operation;

    private sealed record Transfer(int From, int To, long AmountInCents) : Operation;

    private sealed record Reverse(int Pick) : Operation;

    private sealed record LedgerTotals(long Debits, long Credits, long BankBalance);

    private sealed record AttemptedTransfer(int TransactionId, int From, int To, long AmountInCents, bool Settled)
    {
        public bool Reversed { get; set; }
    }

    private sealed class LedgerModel(List<Account> accounts)
    {
        public List<Account> Accounts { get; } = accounts;

        public long[] Balances { get; } = new long[accounts.Count];

        public List<AttemptedTransfer> Transfers { get; } = [];
    }

    private sealed class Outcomes
    {
        public int Deposits { get; set; }

        public int SettledTransfers { get; set; }

        public int RefusedTransfers { get; set; }

        public int SettledReversals { get; set; }

        public int RefusedReversals { get; set; }
    }
}
