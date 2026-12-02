
using infra.Entities;

using service;

namespace UnitTests;

public class HolidayAccrualTests
{
    private const  decimal DefaultRate = 2.08m;
    

    public static TheoryData<decimal, decimal, int, int, decimal> AccrualScenarios => new()
    {
        { 2.08m, 7.4m, 30, 30, 15.39m }, // Full-time full month
        { 2.08m, 4.0m, 30, 30, 8.32m }, // Part-time 20h/w full month
        { 2.08m, 7.4m, 15, 30, 7.77m }, //Full-time, half month
        { 2.08m, 0.00m, 30, 30, 0.00m }, // zero working hours
        { 2.08m, 7.4m, 0, 30, 0.00m }, // five days working , 0 days
        {
            2.08m, 7.4m, 30, 31, 15.39m
        }, // 31-day month cap (30 * 0.07 clamped to 2.08)                                                                                              
        {
            2.08m, 7.4m, 31, 31, 15.39m
        }, // Full 31-day month                                                                                                                         
        {
            2.08m, 7.4m, 28, 28, 15.39m
        }, // Full February (28 days)                                                                                                                   
        {
            2.16m, 7.4m, 30, 30, 15.98m
        }, // Updated preset rate (#35)                                                                                                                 
        { 0.00m, 7.4m, 30, 30, 0.00m }, // Zero rate 

    };

    [Theory]
    [InlineData(-1, 30)]
    [InlineData(15, -5)]
    [InlineData(5, 0)]
    [InlineData(31, 30)]
    public void CalculateMonthlyAccrualHours_InvalidDayCount_ThrowsArgumentOutOfRangeException(
        int activeDays, int totalDays)
    {
        var has = new HolidayAccrualService();
        var schedules = CreateWeekDaySchedule(7.4m);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            has.CalculateMonthlyAccrualHours(DefaultRate, schedules, activeDays, totalDays));

    }

    [Theory]
    [MemberData(nameof(AccrualScenarios))]
    public void CalculateMonthlyAccrualHours_ValidInputs_ReturnsExpected(
        decimal rate,
        decimal dailyHours,
        int activeDays,
        int totalDays,
        decimal expectedHours)
    {

        var has = new HolidayAccrualService();
        var schedules = CreateWeekDaySchedule(dailyHours);

        decimal result = has.CalculateMonthlyAccrualHours(rate, schedules, activeDays, totalDays);

        Assert.Equal(expectedHours, result);
    }

    [Fact]
    public void CalculateMonthlyAccrualHours_UnevenWeekdaySchedule_Return8Point32()
    {
        var has = new HolidayAccrualService();
        var schedules = new List<WorkSchedule>
        {
            new() { Weekday = 1, Hours = 8.0m },
            new() { Weekday = 2, Hours = 8.0m },
            new() { Weekday = 3, Hours = 4.0m },
            new() { Weekday = 4, Hours = 0.0m },
            new() { Weekday = 5, Hours = 0.0m },
        };

        decimal result = has.CalculateMonthlyAccrualHours(DefaultRate, schedules, 30, 30);

        Assert.Equal(8.32m, result);
    }

    [Fact]
    public void CalculateMonthlyAccrualHours_WithWeekendSchedules_IgnoresWeekends()
    {
        var has = new HolidayAccrualService();

        var schedules = CreateWeekDaySchedule(7.4m);
        schedules.Add(new WorkSchedule { Weekday = 6, Hours = 5.0m });
        schedules.Add(new WorkSchedule { Weekday = 7, Hours = 5.0m });

        decimal result = has.CalculateMonthlyAccrualHours(DefaultRate, schedules, 30, 30);
        
        Assert.Equal(15.39m, result);
    }

    [Fact]
    public void CalculateMonthlyAccrualHours_EmptyScheduleList_ReturnsZero()
    {
        var has = new HolidayAccrualService();
        var schedules = new List<WorkSchedule>();

        decimal result = has.CalculateMonthlyAccrualHours(DefaultRate, schedules, 30, 30);
        
        Assert.Equal(0.00m, result);
    }

    private static List<WorkSchedule> CreateWeekDaySchedule(decimal dailyHours) =>
        Enumerable.Range(1, 5)
            .Select(d => new WorkSchedule { Weekday = d, Hours = dailyHours })
            .ToList();

}
