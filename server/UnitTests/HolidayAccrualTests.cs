
using infra.Entities;
using Enumerable = System.Linq.Enumerable;

using service;

namespace UnitTests;

public class HolidayAccrualTests
{
    [Fact]
    public void CalculateMonthlyAccrualHours_FullTimeFullMonth_Returns15Point39() //happy path
    {
        var has = new HolidayAccrualService();
        var schedules = CreateWeekDaySchedule(7.4m);

        decimal result = has.CalculateMonthlyAccrualHours(2.08m, schedules, 30, 30);

        Assert.Equal(15.39m, result);

    }

    [Fact]
    public void CalculateMonthlyAccrualHours_FullTimeHalfMonth_Returns7Point77()

    {
        var has = new HolidayAccrualService();
        var schedules = CreateWeekDaySchedule(7.4m);

        decimal result = has.CalculateMonthlyAccrualHours(2.08m, schedules, 15, 30);
        
        Assert.Equal(7.77m, result);
        
    }

    private static List<WorkSchedule> CreateWeekDaySchedule(decimal dailyHours) =>
        Enumerable.Range(1, 5)
            .Select(d => new WorkSchedule { Weekday = d, Hours = dailyHours })
            .ToList();

}
