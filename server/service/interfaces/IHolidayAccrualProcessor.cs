namespace service.interfaces;

public interface IHolidayAccrualProcessor
{
    Task<int> AccrueMonthForAllActiveUsersAsync(int year, int month, CancellationToken ct = default); 
}