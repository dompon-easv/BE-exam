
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
            new DateOnly(2026,10,9),
            new DateOnly(2026, 10,12),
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
}