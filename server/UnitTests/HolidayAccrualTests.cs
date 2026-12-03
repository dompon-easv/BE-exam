
using System.Runtime.InteropServices.JavaScript;
using infra.Entities;

using service;

namespace UnitTests;

public class HolidayAccrualTests
{
    private const decimal DefaultRate = 2.08m;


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

    [Theory]
    [InlineData("2026-01-01", null, 2026, 9, 30)] // Full month     
    [InlineData("2026-09-16", null, 2026, 9,
        15)] // Mid-month start                                                                                                      
    [InlineData("2026-01-01", "2026-09-10", 2026, 9,
        10)] // Mid-month end                                                                                                        
    [InlineData("2026-09-15", "2026-09-15", 2026, 9,
        1)] // Single-day overlap                                                                                                   
    [InlineData("2028-01-01", null, 2028, 2,
        29)] // Leap-year February                                                                                                   
    [InlineData("2026-10-01", null, 2026, 9,
        0)] // Starts after month                                                                                                   
    [InlineData("2025-01-01", "2026-08-31", 2026, 9, 0)] // Ended before month     
    public void CountActiveDaysInMonth_VariousRanges_ReturnsExpectedDays(
        string startStr,
        string? endStr,
        int year,
        int month,
        int expectedDays)
    {
        var has = new HolidayAccrualService();
        var start = DateOnly.Parse(startStr);
        DateOnly? end = endStr is null ? null : DateOnly.Parse(endStr);

        int result = has.CountActiveDaysInMonth(start, end, year, month);

        Assert.Equal(expectedDays, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void CountActiveDaysInMonth_InvalidMonth_ThrowsArgumentOutOfRangeException(int month)
    {
        var has = new HolidayAccrualService();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            has.CountActiveDaysInMonth(new DateOnly(2026, 1, 1), null, 2026, month));
    }

    [Theory]
    [InlineData(2026, 8, "2025-09-01", "2026-08-31", "2025-09-01",
        "2026-12-31")] // Aug belongs to prior Sep..Aug year                                                           
    [InlineData(2026, 9, "2026-09-01", "2027-08-31", "2026-09-01",
        "2027-12-31")] // Sep starts new Sep..Aug year                                                                 
    [InlineData(2027, 1, "2026-09-01", "2027-08-31", "2026-09-01", "2027-12-31")] // Jan belongs to Sep 2026..Aug 2027 
    public void CreateHolidayPeriod_HolidayAct_ResolveCorrectBoundaries(
        int year,
        int month,
        string expectedEarnStart,
        string expectedEarnEnd,
        string expectedUseStart,
        string expectedUseEnd)
    {
        var has = new HolidayAccrualService();
        var userId = Guid.NewGuid();
        var agreementId = Guid.NewGuid();
        var detail = new VacationDetail
        {
            AgreementId = agreementId,
            EarningStartDay = 1,
            EarningStartMonth = 9,
            EarningEndDay = 31,
            EarningEndMonth = 8,
            EarningEndOffset = 1,
            UsageStartDay = 1,
            UsageStartMonth = 9,
            UsageEndDay = 31,
            UsageEndMonth = 12,
            UsageEndOffset = 1
        };

        HolidayPeriod result = has.CreateHolidayPeriod(userId, detail, year, month);
        
        Assert.Equal(userId, result.UserId);
        Assert.Equal(agreementId, result.AgreementId);
        Assert.Equal(DateOnly.Parse(expectedEarnStart), result.EarningStart);
        Assert.Equal(DateOnly.Parse(expectedEarnEnd), result.EarningEnd);                                                                                                              
        Assert.Equal(DateOnly.Parse(expectedUseStart), result.UsageStart);                                                                                                             
        Assert.Equal(DateOnly.Parse(expectedUseEnd), result.UsageEnd); 
    }
    
    
    [Fact]
    public void CreateHolidayPeriod_MissingRuleFields_ThrowsInvalidOperationException()                                                                                           
    {                                                                                                                                                                             
        var has = new HolidayAccrualService();                                                                                                                                    
        var incompleteDetail = new VacationDetail { AgreementId = Guid.NewGuid() };                                                                                               
                                                                                                                                                                                  
        Assert.Throws<InvalidOperationException>(() =>                                                                                                                            
            has.CreateHolidayPeriod(Guid.NewGuid(), incompleteDetail, 2026, 9));                                                                                                  
    } 
    
    [Theory]                                                                                                                                                                      
    [InlineData(0)]                                                                                                                                                               
    [InlineData(13)]                                                                                                                                                              
    public void CreateHolidayPeriod_InvalidMonth_ThrowsArgumentOutOfRangeException(int month)                                                                                     
    {                                                                                                                                                                             
        var has = new HolidayAccrualService();                                                                                                                                    
        var detail = new VacationDetail                                                                                                                                           
        {                                                                                                                                                                         
            AgreementId = Guid.NewGuid(),                                                                                                                                         
            EarningStartDay = 1, EarningStartMonth = 9,                                                                                                                           
            EarningEndDay = 31, EarningEndMonth = 8, EarningEndOffset = 1,                                                                                                        
            UsageStartDay = 1, UsageStartMonth = 9,                                                                                                                               
            UsageEndDay = 31, UsageEndMonth = 12, UsageEndOffset = 1                                                                                                              
        };                                                                                                                                                                        
                                                                                                                                                                                  
        Assert.Throws<ArgumentOutOfRangeException>(() =>                                                                                                                          
            has.CreateHolidayPeriod(Guid.NewGuid(), detail, 2026, month));                                                                                                        
    }                                                                                                                                                                             
                                                                                                                                                                                  
    [Fact]                                                                                                                                                                        
    public void CreateHolidayPeriod_EndDay29InNonLeapFeb_ClampsToFeb28()                                                                                                          
    {                                                                                                                                                                             
        var has = new HolidayAccrualService();                                                                                                                                    
        var detail = new VacationDetail                                                                                                                                           
        {                                                                                                                                                                         
            AgreementId = Guid.NewGuid(),                                                                                                                                         
            EarningStartDay = 1, EarningStartMonth = 3,                                                                                                                           
            EarningEndDay = 29, EarningEndMonth = 2, EarningEndOffset = 1,                                                                                                        
            UsageStartDay = 1, UsageStartMonth = 3,                                                                                                                               
            UsageEndDay = 29, UsageEndMonth = 2, UsageEndOffset = 1                                                                                                               
        };                                                                                                                                                                        
                                                                                                                                                                                  
        HolidayPeriod result = has.CreateHolidayPeriod(Guid.NewGuid(), detail, 2026, 3);                                                                                          
                                                                                                                                                                                  
        Assert.Equal(new DateOnly(2027, 2, 28), result.EarningEnd);                                                                                                               
        Assert.Equal(new DateOnly(2027, 2, 28), result.UsageEnd);                                                                                                                 
    }                      

    // TODO (#22 Step 2B - IntegrationTests): Add server/IntegrationTests/HolidayAccrualIntegrationTests.cs (using CustomWebApplicationFactory):
    // - Active full-time employee accrues 15.39m into HolidayPeriod + HolidayLedgerEntry (MonthlyAccrual) for the target month.
    // - Running accrual twice for the same (year, month) is idempotent (still 1 HolidayLedgerEntry row).
    // - Mid-month contract pro-rates accrued hours proportionally using Ferieloven 0.07 rule.
    // - Inactive user (IsActive = false) or user with no overlapping Contract receives no accrual row.
    // - Uses the VacationDetail version whose ValidFrom/ValidTo covers the accrued month (#35 temporal immutability).

    private static List<WorkSchedule> CreateWeekDaySchedule(decimal dailyHours) =>
        Enumerable.Range(1, 5)
            .Select(d => new WorkSchedule { Weekday = d, Hours = dailyHours })
            .ToList();

}
