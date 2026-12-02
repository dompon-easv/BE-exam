using System.Runtime.InteropServices.JavaScript;
using LinqToDB.Mapping;

namespace infra.Entities;

public enum HolidayLedgerEntryType
{
    MonthlyAccrual,
    ScheduleAdjustment
}

[Table("holiday_ledger_entries")]
public class HolidayLedgerEntry
{
    [PrimaryKey] 
    [Column("id")]
    public Guid id { get; set; } = Guid.NewGuid();
    
    [Column("holiday_period_id"), NotNull]
    public Guid HolidayPeriodId { get; set; }
    
    [Column("entry_type")]
    public HolidayLedgerEntryType EntryType { get; set; }
    
    [Column("year"), NotNull]
    public int Year { get; set; }
    
    [Column("month"), NotNull]
    public int Month { get; set; }
    
    [Column("hours"), NotNull]
    public decimal Hours { get; set; }

    [Column("created_at"), NotNull]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;







}