using infra.Entities;

namespace service.DTOs;

//employee chooses which HolidayPeriod(Week 1-5 or Week 6) to deduct from
public record CreateHolidayRequestDto(
    Guid BalanceId,
    DateOnly StartDate,
    DateOnly EndDate);
    
    public record HolidayRequestResponseDto(
        Guid Id,
        Guid UserId, 
        Guid BalanceId,                                                                                                                                                           
        DateOnly StartDate,                                                                                                                                                       
        DateOnly EndDate,                                                                                                                                                         
        decimal HoursDeducted,                                                                                                                                                    
        bool IsMainHoliday, 
        HolidayRequestStatus Status,                                                                                                                                              
        DateTime CreatedAt,
        Guid? ReviewedById = null,
        DateTime? ReviewedAt = null);