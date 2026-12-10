
using infra.Entities;
using service;

namespace UnitTests;

public class HolidayCalculatorTests
{
    private readonly HolidayCalculator _sut = new();


    private static Contract CreateContract(DateOnly from, DateOnly? to, params decimal[] monToFriHours)
    {
        var contractId = Guid.NewGuid();
        return new Contract()
        {
            Id = contractId,
            ValidFrom = from,
            ValidTo = to,
            WorkSchedules = monToFriHours
                .Select((hours, index) => new WorkSchedule
                {
                    ContractId = contractId,
                    Weekday = index + 1, //weekday = 1 Monday... 5 = Friday
                    Hours = hours
                })
                .ToList()
        };
    }

    private static Contract CreateStandardFullTimeContract(DateOnly from, DateOnly? to = null) =>
        CreateContract(from, to, 7.5m, 7.5m, 7.5m, 7.5m, 7.0m); //standard 37h (mon-thu 7.5h, fri 7.0h

    [Fact]
    public void CalculateDeduction_FullTimeMonToFri_Returns5DaysAnd37Hours()
    {
        // Mon-Fri uneven full-time (37h / 8 daily)
        var contracts = new[] { CreateStandardFullTimeContract(new DateOnly(2026, 1, 1)) };

        var result = _sut.CalculateDeduction(
            new DateOnly(2026, 10, 5), //Monday
            new DateOnly(2026, 10, 9), //Friday
            contracts,
            new HashSet<DateOnly>());

        Assert.Equal(5, result.WorkingDays);
        Assert.Equal(37.00m, result.HoursDeducted);
    }

    [Theory]
    [InlineData("2026-10-08", 7.50)] //Thursday = 7.5h
    [InlineData("2026-10-09", 7.00)] //Friday = 7h
    public void CalculateDeduction_SIngleFullTimeWeekday_DeductsExactWeekdayHours(
        string dateStr,
        double expectedHours)
    {
        var contracts = new[] { CreateStandardFullTimeContract(new DateOnly(2026, 1, 1)) };
        var date = DateOnly.Parse(dateStr);

        var result = _sut.CalculateDeduction(date, date, contracts, new HashSet<DateOnly>());

        Assert.Equal(1, result.WorkingDays);
        Assert.Equal((decimal)expectedHours, result.HoursDeducted);
    }

    [Fact]
    public void CalculateDeduction_Weekend_SkipsSaturdayAndSunday()
    {
        var contracts = new[] { CreateStandardFullTimeContract(new DateOnly(2026, 1, 1)) };

        //fri oct 9 (7h) + mon oct 12 (7.5h) = 2 working days , 14.50h
        var result = _sut.CalculateDeduction(
            new DateOnly(2026, 10, 9),
            new DateOnly(2026, 10, 12),
            contracts,
            new HashSet<DateOnly>());

        Assert.Equal(2, result.WorkingDays);
        Assert.Equal(14.50m, result.HoursDeducted);
    }

    [Fact]
    public void CalculateDeduction_IncludesClosedDays_SkipsClosedDay()
    {
        var contracts = new[] { CreateStandardFullTimeContract(new DateOnly(2026, 1, 1)) };
        var closedDays = new HashSet<DateOnly>() { new(2026, 12, 24) };

        //full week - thursday closed day = 4days, 29.50h
        var result = _sut.CalculateDeduction(
            new DateOnly(2026, 12, 21),
            new DateOnly(2026, 12, 25),
            contracts,
            closedDays);

        Assert.Equal(4, result.WorkingDays);
        Assert.Equal(29.50m, result.HoursDeducted);
    }

    [Fact]
    public void CalculateDeduction_PartTimeWithZeroHourDays_SkipZeroHourWeekdays()
    {
        //mon 8h, tue 8h, wed 4h, thu 0h, fri 0h = 20h 
        var contracts = new[] { CreateContract(new DateOnly(2026, 1, 1), null, 8m, 8m, 4m, 0m, 0m) };
        var result = _sut.CalculateDeduction(
            new DateOnly(2026, 10, 5),
            new DateOnly(2026, 10, 9),
            contracts,
            new HashSet<DateOnly>());

        Assert.Equal(3, result.WorkingDays);
        Assert.Equal(20.00m, result.HoursDeducted);
    }

    [Fact]
    public void CalculateDeduction_ContractChangeMidHoliday_UsesActiveSchedulePerDay()
    {
        //mon-wed on standard full-time , thu -fri on new 4.0h/day contract (8h overall
        var contracts = new[]
        {
            CreateStandardFullTimeContract(new DateOnly(2026, 1, 1), new DateOnly(2026, 10, 7)),
            CreateContract(new DateOnly(2026, 10, 8), null, 4.0m, 4.0m, 4.0m, 4.0m, 4.0m)
        };
        var result = _sut.CalculateDeduction(
            new DateOnly(2026, 10, 5),
            new DateOnly(2026, 10, 9),
            contracts,
            new HashSet<DateOnly>());

        Assert.Equal(5, result.WorkingDays);
        Assert.Equal(30.50m, result.HoursDeducted);
    }

    [Fact]
    public void CalculateDeduction_EndDateBeforeStartDate_ThrowsInvalidOperationException()
    {
        var contracts = Array.Empty<Contract>();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _sut.CalculateDeduction(
                new DateOnly(2026, 10, 10),
                new DateOnly(2026, 10, 5),
                contracts,
                new HashSet<DateOnly>()));
    }

    [Fact]
    public void CalculateDeduction_NoContractOnWeekday_ThrowsInvalidOperationException()
    {
        var contracts = new[] { CreateStandardFullTimeContract(new DateOnly(2026, 10, 8)) };

        Assert.Throws<InvalidOperationException>(() =>
            _sut.CalculateDeduction(
                new DateOnly(2026, 10, 5),
                new DateOnly(2026, 10, 9),
                contracts,
                new HashSet<DateOnly>()));
    }
    
    
    [Fact]
    public void CalculateScheduleConversionDelta_FullTimeToPartTime_ReducesHoursKeepingDaysEqual()
    {
        // Delta = (newHours - currentAvailableHours): the exact positive or negative hour                                                                                            
        // adjustment inserted into holiday_ledger_entries so SUM(hours) reflects the new                                                                                             
        // schedule without overwriting past MonthlyAccrual records.  
        
        //74h at 37h/wk  = 10 days -> at 20h/wk = 40h -> delta = -34h
        var delta = _sut.CalculateScheduleConversionDelta(
            currentAvailableHours: 74.00m,
            oldWeeklyHours: 37.00m,
            newWeeklyHours: 20.00m);

        Assert.Equal(-34.00m, delta);
    }

    [Fact]
    public void CalculateScheduleConversionDelta_PartTimeToFullTime_IncreaseHoursKeepingDaysEqual()
    {
        // from 40h at 20h weekly  = 10days to 37h week = 74h -> delta = +34h
        var delta = _sut.CalculateScheduleConversionDelta(
            currentAvailableHours: 40.00m,
            oldWeeklyHours: 20.00m,
            newWeeklyHours: 37.00m);

        Assert.Equal(34.00m, delta);
    }

    [Theory]
    [InlineData(74.00, 37.0, 37.0)] // Unchanged weekly hours -> 0.00h delta     
    [InlineData(0.00, 37.0, 20.0)] // Zero balance -> 0.00h delta  
    public void CalculateScheduleConversionDelta_NoChangeOrZeloBalance_ReturnsZero(
        double availableHours,
        double oldWeeklyHours,
        double newWeeklyHours)
    {
        var delta = _sut.CalculateScheduleConversionDelta(
            (decimal)availableHours,
            (decimal)oldWeeklyHours,
            (decimal)newWeeklyHours);

        Assert.Equal(0, delta);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(37, 0)]
    [InlineData(-5, 20)]
    public void CalculateScheduleConversionDelta_NonPositiveWeeklyHours_ThrowsArgumentOutOfRange(
        decimal oldWeekly,
        decimal newWeekly)
    {
        //weekly hours must be positive 
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _sut.CalculateScheduleConversionDelta(74.00m, (decimal)oldWeekly, (decimal)newWeekly));
    }

    [Fact]
    public void CanCoverWithDebt_SufficientBalance_ReturnsTrue()
    {
        //30.00h available covers 14.50h with no debts needed
        bool allowed = _sut.CanCoverWithDebt(
            availableHours: 30.00m,
            hoursDeducted: 14.50m,
            maxDebtHours: 37.00m,
            remainingAccrualUntilPeriodEnd: 0.00m);
        
        Assert.True(allowed);
    }

    [Fact]
    public void CanCoverDebt_WithinOneWeekAndNonNegativeOnAug31_ReturnsTrue()
    {
        //10.00h -37.00h = -27.00h( within 37.00h debt cap) and -27.00h + 60.00h remaining >= 0 on Aug 31
        bool allowed = _sut.CanCoverWithDebt(
            availableHours: 10.00m,
            hoursDeducted: 37.00m,
            maxDebtHours: 37.00m,
            remainingAccrualUntilPeriodEnd: 60.00m);
        
        Assert.True(allowed);
    }

    [Fact]
    public void CanCoverWithDebt_ExceedsOneWeekDebtCap_ReturnsFalse()
    {
        //10.00h - 52.00h = -42.00h ( exceeds 37h max 1-week, even Aug 31 would be positive)
        bool allowed = _sut.CanCoverWithDebt(
            availableHours: 10.00m,
            hoursDeducted: 52.00m,
            maxDebtHours: 37.00m,
            remainingAccrualUntilPeriodEnd: 100.00m);
        
        Assert.False(allowed);
    }

    [Fact]
    public void CanCoverWithDebt_WithinDebtCapButNegativeOnAug31_ReturnsFalse()
    {
        //0.00h - 30.00h = -30.00h ,but 15.50h accrues before Aug 31 -> -14.5h < 0
        bool allowed = _sut.CanCoverWithDebt(
            availableHours: 00.00m,
            hoursDeducted: 30.00m,
            maxDebtHours: 37.00m,
            remainingAccrualUntilPeriodEnd: 14.50m);
        
        Assert.False(allowed);
    }
}