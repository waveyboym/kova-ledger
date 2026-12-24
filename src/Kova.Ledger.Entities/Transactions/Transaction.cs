using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Common;
using Kova.Ledger.Entities.Customers;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Entities.Transactions;

[Table("Transactions")]
[Index(nameof(IdempotencyKey), IsUnique = true)]
public class Transaction : EntityWithPublicId
{
    [Required]
    public Guid IdempotencyKey { get; set; }

    [Required]
    [EnumDataType(typeof(TransactionType))]
    public TransactionType Type { get; set; }

    [Required]
    [EnumDataType(typeof(TransactionStatus))]
    public TransactionStatus Status { get; set; }

    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(ReversesTransaction))]
    public int? ReversesTransactionId { get; set; }

    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Transaction? ReversesTransaction { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(SourceAccount))]
    public int SourceAccountId { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Account? SourceAccount { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(DestinationAccount))]
    public int DestinationAccountId { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Account? DestinationAccount { get; set; }

    [Required]
    [Range(typeof(long), "1", "9999999999", ErrorMessage = "Amount must be a positive value.")]
    public long AmountInCents { get; set; }

    [StringLength(255)]
    public string? Description { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(InitiatedByCustomer))]
    public int InitiatedBy { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Customer? InitiatedByCustomer { get; set; }

    [Required]
    [Range(typeof(DateTime), "2026-12-23", "2099-12-31", ErrorMessage = "Date must be between 2026-12-23 and 2099-12-31.")]
    public DateTime InitiatedAt { get; set; }

    [Range(typeof(DateTime), "2026-12-23", "2099-12-31", ErrorMessage = "Date must be between 2026-12-23 and 2099-12-31.")]
    public DateTime? SettledAt { get; set; }

    [Range(typeof(DateTime), "2026-12-23", "2099-12-31", ErrorMessage = "Date must be between 2026-12-23 and 2099-12-31.")]
    public DateTime? FailedAt { get; set; }

    [StringLength(255)]
    public string? FailureReason { get; set; }
}
