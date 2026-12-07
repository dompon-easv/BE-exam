
using LinqToDB.Mapping;

namespace infra.Entities;
public enum HolidayRequestStatus                                                                                                                                              
{                                                                                                                                                                             
    Pending,                                                                                                                                                                  
    Approved,                                                                                                                                                                 
    Rejected,                                                                                                                                                                 
    CancellationRequested,                                                                                                                                                    
    Cancelled                                                                                                                                                                 
}  

[Table("holiday_requests")]
public class HolidayRequest
{
    [PrimaryKey]
    [Column("id")] 
    public Guid Id { get; set; } = Guid.NewGuid();
    
    [Column("user_id"), NotNull]                                                                                                                                              
    public Guid UserId { get; set; }                                                                                                                                          
                                                                                                                                                                                  
    [Column("balance_id"), NotNull]                                                                                                                                           
    public Guid BalanceId { get; set; }    
    
    [Column("start_date"), NotNull]                                                                                                                                           
    public DateOnly StartDate { get; set; }                                                                                                                                   
                                                                                                                                                                                  
    [Column("end_date"), NotNull]                                                                                                                                             
    public DateOnly EndDate { get; set; } 
    
    [Column("hours_deducted"), NotNull]                                                                                                                                       
    public decimal HoursDeducted { get; set; }                                                                                                                                
                                                                                                                                                                                  
    [Column("is_main_holiday"), NotNull]                                                                                                                                      
    public bool IsMainHoliday { get; set; }                                                                                                                                   
                                                                                                                                                                                  
    [Column("status"), NotNull]                                                                                                                                               
    public HolidayRequestStatus Status { get; set; } = HolidayRequestStatus.Pending;
    
    [Column("created_at"), NotNull]                                                                                                                                           
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;                                                                                                                
                                                                                                                                                                                  
    [Column("reviewed_by_id")]                                                                                                                                                
    public Guid? ReviewedById { get; set; }                                                                                                                                   
                                                                                                                                                                                  
    [Column("reviewed_at")]                                                                                                                                                   
    public DateTime? ReviewedAt { get; set; }    
}