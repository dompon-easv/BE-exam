using infra.Entities;
using LinqToDB;
using LinqToDB.Data;

namespace infra.data;

public class AppDataConnection(DataOptions<AppDataConnection> options) : DataConnection(options.Options)
{
    public ITable<User> Users => this.GetTable<User>();
    public ITable<VacationAgreement> VacationAgreements => this.GetTable<VacationAgreement>();
    public ITable<VacationDetail> VacationDetails => this.GetTable<VacationDetail>();
    public ITable<ClosedDay> ClosedDays => this.GetTable<ClosedDay>();
    public ITable<Contract> Contracts => this.GetTable<Contract>();
    public ITable<WorkSchedule> WorkSchedules => this.GetTable<WorkSchedule>();

    public ITable<HolidayPeriod> HolidayPeriods => this.GetTable<HolidayPeriod>();
    public ITable<HolidayRequest> HolidayRequests => this.GetTable<HolidayRequest>();
    public ITable<HolidayTransferRequest> HolidayTransferRequests => this.GetTable<HolidayTransferRequest>();
    public ITable<HolidayLedgerEntry> HolidayLedgerEntries => this.GetTable<HolidayLedgerEntry>();
}