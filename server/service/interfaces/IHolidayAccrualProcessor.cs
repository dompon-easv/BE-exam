using infra.Entities;

namespace service.interfaces;

public interface IHolidayAccrualProcessor
{
    Task<int> AccrueMonthForAllActiveUsersAsync(int year, int month, CancellationToken ct = default);
    Task<int> AccrueToDateAsync(Guid userId, DateOnly? targetDate = null, CancellationToken ct = default);
    
    //IReadOnly = does not allow anything else that read, but it's only applied on return,
    // in the method body we can modify it
    Task<(IReadOnlyList<HolidayPeriod> VirtualPeriods, IReadOnlyList<HolidayLedgerEntry> VirtualEntries)> SimulateAccrualsAsync(Guid userId, DateOnly targetDate, CancellationToken ct = default);    
}