
using LinqToDB.Mapping;

namespace infra.Entities;
public enum TransferRequestStatus                                                                                                                                             
{                                                                                                                                                                             
    Pending,                                                                                                                                                                  
    Approved,                                                                                                                                                                 
    Rejected                                                                                                                                                                  
} 
[Table("holiday_transfer_requests")]
public class HolidayTransferRequest
{
    [PrimaryKey]                                                                                                                                                              
    [Column("id")]                                                                                                                                                            
    public Guid Id { get; set; } = Guid.NewGuid();                                                                                                                            
                                                                                                                                                                              
    [Column("user_id"), NotNull]                                                                                                                                              
    public Guid UserId { get; set; }                                                                                                                                          
                                                                                                                                                                              
    [Column("from_balance_id"), NotNull]                                                                                                                                      
    public Guid FromBalanceId { get; set; }                                                                                                                                   
                                                                                                                                                                              
    [Column("to_balance_id"), Nullable]                                                                                                                                        
    public Guid? ToBalanceId { get; set; }                                                                                                                                     
                                                                                                                                                                              
    [Column("hours"), NotNull]                                                                                                                                                
    public decimal Hours { get; set; }                                                                                                                                        
                                                                                                                                                                              
    [Column("status"), NotNull]                                                                                                                                               
    public TransferRequestStatus Status { get; set; } = TransferRequestStatus.Pending;                                                                                        
                                                                                                                                                                              
    [Column("created_at"), NotNull]                                                                                                                                           
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;                                                                                                                
                                                                                                                                                                              
    [Column("reviewed_by_id")]                                                                                                                                                
    public Guid? ReviewedById { get; set; }                                                                                                                                   
                                                                                                                                                                              
    [Column("reviewed_at")]                                                                                                                                                   
    public DateTime? ReviewedAt { get; set; }       
}