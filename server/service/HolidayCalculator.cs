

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
        //rejected inverted date ranges before iterating
        if (endDate < startDate)
            throw new ArgumentOutOfRangeException(nameof(endDate), "End date cannot be earlier than start date.");

        int workingDays = 0;
        decimal totalHours = 0m;
        
        //iterate day-by-day inclusively se weekday-specific hours  and mid-week changes stay exact
        for (var day = startDate; day <= endDate; day = day.AddDays(1))
        {
            //weekends never deduct holiday hours
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                continue;
            
            //public holidays and company closed days never consume employee holiday hours 
            if(closedDays.Contains(day))
                continue;
            
            //resolve the employee contract active on this specific date (mid-holiday schedule transitions
            var activeContract = contracts.FirstOrDefault(c =>
                c.ValidFrom <= day && (c.ValidTo == null || c.ValidTo >= day));
            
            //fail cleanly if requested dates lack an active contract 
            if (activeContract is null)
                throw new InvalidOperationException($"No active contract covering requested date {day:yyyy-MM-dd}");
            
            //System.DayOfWeek maps Monday=1..Friday=5, matching WorkSchedule.Weekday
            int isoWeekDay = (int)day.DayOfWeek;

            decimal dayHours = activeContract.WorkSchedules
                .Where(ws => ws.Weekday == isoWeekDay && ws.Hours > 0m)
                .Sum(ws => ws.Hours);
            
            //part-time 0h weekdays (eg. thursdays and fridays off) do not count as deducted holiday days or hours
            if (dayHours > 0m)
            {
                workingDays++;
                totalHours += dayHours;
            }
        }
        //round final sum to 2 decimal 
        return new HolidayDeductionResult(
            workingDays,
            Math.Round(totalHours, 2, MidpointRounding.AwayFromZero));

    }

    public decimal CalculateScheduleConversionDelta(decimal currentAvailableHours,
        decimal oldWeeklyHours,
        decimal newWeeklyHours)
    {
        //both weekly schedules must be positive to avoid division by zero 
        if(oldWeeklyHours <= 0m)
            throw new ArgumentOutOfRangeException(nameof(oldWeeklyHours), "Old weekly hours must be positive");

        if (newWeeklyHours <= 0m)
            throw new ArgumentOutOfRangeException(nameof(newWeeklyHours), "New weekly hours must be positive");
        
        //when balance is zero or weekly hours didnt change
        if (currentAvailableHours == 0m || oldWeeklyHours == newWeeklyHours)
            return 0.00m;
        
        //preserve day count - days = currentAvailableHours / (oldWeeklyHours /5)
        decimal newHours = Math.Round(
            currentAvailableHours * (newWeeklyHours / oldWeeklyHours),
            2,
            MidpointRounding.AwayFromZero);
        
        //delta - change to insert into holiday_ledger_entries so sum(hours) equal newHours
        return Math.Round(newHours - currentAvailableHours, 2, MidpointRounding.AwayFromZero);
    }
}