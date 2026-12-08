using infra.Entities;
using service.DTOs;

namespace service;

public interface IHolidayCalculator
{
    HolidayDeductionResult CalculateDeduction(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<Contract> contracts,
        IReadOnlySet<DateOnly> closedDays);
}