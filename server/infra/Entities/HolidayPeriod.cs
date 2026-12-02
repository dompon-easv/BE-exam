using LinqToDB.Mapping;

namespace infra.Entities;

[Table("holiday_periods")]
public class HolidayPeriod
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
    

}