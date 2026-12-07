namespace service.interfaces;

public interface IHolidayAccrualProcessor
{
    Task<int> AccrueMonthForAllActiveUsersAsync(int year, int month, CancellationToken ct = default);
    Task<int> AccrueToDateAsync(Guid userId, DateOnly? targetDate = null, CancellationToken ct = default);
}