using infra.Entities;
using service.interfaces;

namespace service;

public class HolidayAccrualService : IHolidayAccrualService
{
    public decimal CalculateMonthlyAccrualHours(decimal rate, IReadOnlyCollection<WorkSchedule> schedules, int activeDaysInMonth,
        int totalDaysInMonth)
    {
        throw new NotImplementedException();
    }
}