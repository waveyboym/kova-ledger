using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;

namespace Kova.Ledger.Contracts.Ledger.Services;

public interface ILedgerLineService
{
    public Task<CreateLedgerLineResult> CreateManyAsync(List<CreateLedgerLineCommand> input);
    public Task<GetBalanceResult> GetCustomerAccountBalanceAsync(GetBalanceQuery input);
    public Task<GetBalanceResult> GetBankAccountBalanceAsync(GetBalanceQuery input);
    public Task EnsureBalanceCoversAmountAsync(EnsureBalanceCoversAmountCommand input);
}
