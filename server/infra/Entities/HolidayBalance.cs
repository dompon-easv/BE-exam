using LinqToDB.Mapping;

namespace infra.Entities;

[Table("holiday_balances")]
public class HolidayBalance
{
    [PrimaryKey] 
    [Column("id")] 
    public Guid Id { get; set; } = Guid.NewGuid();
    
    [Column("user_id"), NotNull]
    public Guid UserId { get; set; }
    
    [Column("agreement_id"), NotNull]
    public Guid AgreementId { get; set; }
    
    [Column("earning_start"), NotNull]
    public DateOnly EarningStart { get; set; }
    
    [Column("earning_end"),NotNull]
    public DateOnly EarningEnd { get; set; }
    
    [Column("usage_start"),NotNull]
    public DateOnly UsageStart { get; set; }
    
    [Column("usage_end"),NotNull]
    public DateOnly UsageEnd { get; set; }
    
    [Column("accrued_hours"),NotNull]
    public DateOnly AccruedHours { get; set; }
    
    [Column("used_hours"),NotNull]
    public DateOnly UsedHours { get; set; }
    
    [Column("transferred_in_hours"),NotNull] //hours moved from the previous period
    public DateOnly TransferredInHours { get; set; }
    
    [Column("transferred_out_hours"),NotNull] //hours moved to the next period
    public DateOnly TransferredOutHours { get; set; }
    

}