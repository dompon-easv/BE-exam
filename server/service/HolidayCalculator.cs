

using infra.Entities;
using service.DTOs;

namespace service;

public class HolidayCalculator : IHolidayCalculator
{
    public HolidayDeductionResult CalculateDeduction(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<Contract> contracts,
        IReadOnlySet<DateOnly> closedDays)
    {
        throw new NotImplementedException();
    }
}