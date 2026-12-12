import { useState, useEffect, useCallback } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { HolidayCard } from '../components/HolidayCard';
import { ContractCard, type ContractDto, type DaySchedule } from '../components/ContractCard';
import { RequestsPanel, type PendingRequestDto } from '../components/RequestPanel';
import '../css/view.css';
import { UserModal } from '../components/UserModal.tsx';
import type { UserDto } from '@/components/UserCard.tsx';
import { TransferVacationModal, type VacationPeriodOption } from '../components/TransferVacationModal';
import { ContractModal } from '../components/ContractModal';
import { MyApi, showApiError } from '../api/client';
import type { ContractResponseDto } from '@/api/Api.ts';

interface PeriodState extends VacationPeriodOption {
    type: string;
    expiration: string;
    totalAccruedHours: number;
    transferredHours: number;
    usedHours: number;
    hoursAvailable: number;
}

const DAY_NAMES = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];

function formatMonthYear(dateStr?: string): string {
    if (!dateStr) return '';
    const [year, month] = dateStr.split('-').map(Number);
    if (!year || !month) return dateStr;
    const date = new Date(year, month - 1, 1);
    return date.toLocaleDateString('en-US', { month: 'long', year: 'numeric' });
}

function formatPeriodRange(start?: string, end?: string): string {
    if (!start || !end) return '';
    return `${formatMonthYear(start)} – ${formatMonthYear(end)}`;
}

function parseDateOnly(dateStr?: string): Date | null {
    if (!dateStr) return null;
    const [year, month, day] = dateStr.split('-').map(Number);
    if (!year || !month || !day) return null;
    return new Date(year, month - 1, day);
}

function formatRequestDateRange(startStr?: string, endStr?: string): string {
    const start = parseDateOnly(startStr);
    const end = parseDateOnly(endStr);
    if (!start || !end) return `${startStr ?? ''} – ${endStr ?? ''}`;

    const startMonth = start.toLocaleDateString('en-US', { month: 'long' });
    const endMonth = end.toLocaleDateString('en-US', { month: 'long' });

    if (start.getTime() === end.getTime()) {
        return `${startMonth} ${start.getDate()}, ${start.getFullYear()}`;
    }
    if (start.getFullYear() === end.getFullYear() && start.getMonth() === end.getMonth()) {
        return `${startMonth} ${start.getDate()}–${end.getDate()}, ${start.getFullYear()}`;
    }
    if (start.getFullYear() === end.getFullYear()) {
        return `${startMonth} ${start.getDate()} – ${endMonth} ${end.getDate()}, ${start.getFullYear()}`;
    }
    return `${startMonth} ${start.getDate()}, ${start.getFullYear()} – ${endMonth} ${end.getDate()}, ${end.getFullYear()}`;
}

function formatSubmittedDate(createdAt?: string): string {
    if (!createdAt) return '';
    const date = new Date(createdAt);
    if (Number.isNaN(date.getTime())) return '';
    return `Submitted ${date.toLocaleDateString('en-US', {
        month: 'short',
        day: 'numeric',
        year: 'numeric',
    })}`;
}

function countWeekdays(start: Date, end: Date): number {
    let count = 0;
    const cursor = new Date(start);
    while (cursor <= end) {
        const day = cursor.getDay();
        if (day !== 0 && day !== 6) count++;
        cursor.setDate(cursor.getDate() + 1);
    }
    return Math.max(1, count);
}

function mapToCardDto(c: ContractResponseDto): ContractDto {
    const today = new Date().toISOString().slice(0, 10);

    const badgeLabel =
        c.validTo && c.validTo < today
            ? 'EXPIRED CONTRACT'
            : c.validFrom && c.validFrom > today
                ? 'FUTURE CONTRACT'
                : 'CURRENT CONTRACT';

    const schedule: DaySchedule[] = DAY_NAMES.map((day, idx) => ({
        day,
        hours: c.workSchedules?.find((s) => s.weekday === idx + 1)?.hours ?? 0,
    }));

    return {
        id: c.id ?? '',
        badgeLabel,
        dateRange: `${c.validFrom ?? ''} – ${c.validTo ?? 'Present'}`,
        fte: c.fte ?? 1.0,
        schedule,
        validFrom: c.validFrom,
        validTo: c.validTo ?? undefined,
    };
}

interface EmployeeProfileViewProps {
    role?: string;
}

export function EmployeeProfileView({ role }: EmployeeProfileViewProps) {
    const isSystemOwner = role === 'SystemOwner';
    const navigate = useNavigate();
    const { id } = useParams<{ id: string }>();

    const [employee, setEmployee] = useState<UserDto>({
        id: id || '',
        firstName: '',
        lastName: '',
        email: '',
        initials: '',
        fullName: 'Loading...',
        role: 'Employee',
        pendingRequestsCount: 0,
        status: 'on-track',
    });

    const [requests, setRequests] = useState<PendingRequestDto[]>([]);
    const [isModalOpen, setIsModalOpen] = useState(false);
    const [userToEdit, setUserToEdit] = useState<UserDto | null>(null);
    const [isTransferModalOpen, setIsTransferModalOpen] = useState(false);

    // Real contracts state
    const [contracts, setContracts] = useState<ContractDto[]>([]);
    const [loadingContracts, setLoadingContracts] = useState(true);
    const [isContractModalOpen, setIsContractModalOpen] = useState(false);
    const [contractToEdit, setContractToEdit] = useState<ContractDto | null>(null);

    const [periods, setPeriods] = useState<PeriodState[]>([]);
    const [loadingPeriods, setLoadingPeriods] = useState(true);

    const activeContract =
        contracts.find((c) => c.badgeLabel === 'CURRENT CONTRACT') ?? contracts[0];
    const currentFte = activeContract?.fte ?? 1.0;

    const loadContracts = useCallback(async () => {
        if (!id) {
            setLoadingContracts(false);
            return;
        }
        try {
            setLoadingContracts(true);
            const res = await MyApi.api.contractsGetContracts({ userId: id });
            setContracts((res.data ?? []).map(mapToCardDto));
        } catch (err) {
            showApiError(err, 'Failed to load contracts.');
        } finally {
            setLoadingContracts(false);
        }
    }, [id]);

    const loadUser = useCallback(async () => {
        if (!id) return;
        try {
            const res = await MyApi.api.userGetUserById(id);
            const u = res.data;
            const firstName = u.firstName || '';
            const lastName = u.lastName || '';
            const initials = `${firstName[0] || ''}${lastName[0] || ''}`.toUpperCase();
            setEmployee({
                id: u.id || id,
                firstName,
                lastName,
                email: u.email || '',
                fullName: `${firstName} ${lastName}`.trim(),
                initials: initials || 'U',
                role: u.role || 'Employee',
                pendingRequestsCount: 0,
                status: 'on-track',
            });
        } catch (err) {
            showApiError(err, 'Failed to load employee.');
        }
    }, [id]);

    const loadHolidayPeriods = useCallback(async () => {
        if (!id) {
            setLoadingPeriods(false);
            return;
        }
        try {
            setLoadingPeriods(true);
            const res = await MyApi.api.holidayGetBalance({ userId: id });
            const fetched = (res.data?.periods ?? []).map((p): PeriodState => ({
                id: p.periodId ?? '',
                periodRange: formatPeriodRange(p.earningStart, p.earningEnd),
                type: p.agreementTitle ?? 'Vacation Agreement',
                expiration: formatMonthYear(p.usageEnd),
                totalAccruedHours: p.totalAccruedHours ?? 0,
                transferredHours: p.transferredHours ?? 0,
                usedHours: p.usedHours ?? 0,
                hoursAvailable: p.availableHours ?? 0,
            }));
            setPeriods(fetched);
        } catch (err) {
            showApiError(err, 'Failed to load holiday balances.');
        } finally {
            setLoadingPeriods(false);
        }
    }, [id]);

    const loadPendingRequests = useCallback(async () => {
        if (!id || isSystemOwner) return;
        try {
            const res = await MyApi.api.holidayGetRequests({ userId: id });
            const pending = (res.data ?? [])
                .filter((r) => {
                    const status = String(r.status);
                    return (
                        status === 'Pending' ||
                        status === '0' ||
                        status === 'CancellationRequested' ||
                        status === '3'
                    );
                })
                .map((r): PendingRequestDto => {
                    const start = parseDateOnly(r.startDate);
                    const end = parseDateOnly(r.endDate);
                    const durationDays =
                        start && end
                            ? countWeekdays(start, end)
                            : Math.max(1, Math.round((r.hoursDeducted ?? 0) / 7.4));

                    const status = String(r.status);
                    const isCancellation =
                        status === 'CancellationRequested' || status === '3';
                    const formattedRange = formatRequestDateRange(r.startDate, r.endDate);

                    return {
                        id: r.id ?? '',
                        dates: isCancellation
                            ? `Cancellation request: ${formattedRange}`
                            : formattedRange,
                        submittedDate: formatSubmittedDate(r.createdAt),
                        durationDays,
                        hours: Math.round((r.hoursDeducted ?? 0) * 100) / 100,
                    };
                });
            setRequests(pending);
        } catch (err) {
            showApiError(err, 'Failed to load holiday requests.');
        }
    }, [id, isSystemOwner]);

    useEffect(() => {
        loadUser();
        loadContracts();
        loadHolidayPeriods();
        loadPendingRequests();
    }, [loadUser, loadContracts, loadHolidayPeriods, loadPendingRequests]);

    const handleApprove = async (reqId: string) => {
        try {
            await MyApi.api.holidayApproveRequest(reqId);
            await Promise.all([loadPendingRequests(), loadHolidayPeriods()]);
        } catch (err) {
            showApiError(err, 'Failed to approve vacation request.');
        }
    };

    const handleReject = async (reqId: string) => {
        try {
            await MyApi.api.holidayRejectRequest(reqId);
            await Promise.all([loadPendingRequests(), loadHolidayPeriods()]);
        } catch (err) {
            showApiError(err, 'Failed to reject vacation request.');
        }
    };

    const handleEditUser = () => {
        setUserToEdit(employee);
        setIsModalOpen(true);
    };

    const handleSaveUser = async ({
                                      firstName,
                                      lastName,
                                      email,
                                  }: {
        firstName: string;
        lastName: string;
        email: string;
    }) => {
        if (!id) return;
        try {
            const res = await MyApi.api.userUpdateUser(id, {
                firstName,
                lastName,
                email,
            });
            const u = res.data;
            const updatedFirst = u.firstName || firstName;
            const updatedLast = u.lastName || lastName;
            setEmployee((prev) => ({
                ...prev,
                firstName: updatedFirst,
                lastName: updatedLast,
                email: u.email || email,
                fullName: `${updatedFirst} ${updatedLast}`.trim(),
                initials: `${updatedFirst[0] || ''}${updatedLast[0] || ''}`.toUpperCase() || 'U',
            }));
            setIsModalOpen(false);
        } catch (err) {
            showApiError(err, 'Failed to update employee.');
        }
    };

    const handleDeactivateUser = async (userId: string) => {
        if (!window.confirm(`Deactivate ${employee.fullName}? They will no longer be able to sign in`)) {
            return;
        }
        try {
            await MyApi.api.userDeactivateUser(userId);
            setIsModalOpen(false);
            navigate('/users');
        } catch (err) {
            showApiError(err, 'Failed to deactivate employee.');
        }
    };

    const handleTransferHours = async ({
                                           fromId,
                                           toId,
                                           hours,
                                       }: {
        fromId: string;
        toId: string;
        hours: number;
    }) => {
        if (!id) return;
        try {
            await MyApi.api.holidayTransferTransferDays({
                employeeId: id,
                fromPeriodId: fromId,
                toPeriodId: toId,
                hours,
            });
            setIsTransferModalOpen(false);
            await loadHolidayPeriods();
        } catch (err) {
            showApiError(err, 'Failed to transfer holiday hours.');
        }
    };

    const handleOpenAddContract = () => {
        setContractToEdit(null);
        setIsContractModalOpen(true);
    };

    const handleOpenEditContract = (contract: ContractDto) => {
        setContractToEdit(contract);
        setIsContractModalOpen(true);
    };

    const handleSaveContract = async (savedContract: ContractDto) => {
        if (!id) return;

        const workSchedules = savedContract.schedule
            .map((s, idx) => ({ weekday: idx + 1, hours: s.hours }))
            .filter((s) => s.hours > 0);

        try {
            if (contractToEdit) {
                await MyApi.api.contractsUpdateContract(
                    {
                        fte: savedContract.fte,
                        validFrom: savedContract.validFrom,
                        validTo: savedContract.validTo || null,
                        workSchedules,
                    },
                    { id: contractToEdit.id }
                );
            } else {
                await MyApi.api.contractsCreateContract({
                    userId: id,
                    fte: savedContract.fte,
                    validFrom: savedContract.validFrom,
                    validTo: savedContract.validTo || null,
                    workSchedules,
                });
            }

            setIsContractModalOpen(false);
            setContractToEdit(null);
            await Promise.all([loadContracts(), loadHolidayPeriods()]);
        } catch (err: any) {
            alert(err?.error?.detail || err?.error?.title || 'Failed to save contract.');
            showApiError(err, 'Failed to load vacation agreements.');
        }
    };

    const handleDeleteContract = async (contractId: string) => {
        if (!window.confirm('Delete this future contract?')) {
            return;
        }
        try {
            await MyApi.api.contractsDeleteContract({ id: contractId });
            await Promise.all([loadContracts(), loadHolidayPeriods()]);
        } catch (err) {
            showApiError(err, 'Failed to delete contract.');
        }
    };

    return (
        <div className="profile-page-wrapper">
            <main className="profile-container">
                {/* Back Link */}
                <button
                    type="button"
                    className="back-nav-btn"
                    onClick={() => navigate('/users')}
                >
                    ‹ TEAM MANAGEMENT
                </button>

                {/* Header */}
                <header className="profile-header">
                    <span className="profile-eyebrow">EMPLOYEE VACATION BANK</span>
                    <div className="profile-name-row">
                        <h1 className="profile-title">{employee.fullName}</h1>

                        {isSystemOwner && (
                            <button
                                type="button"
                                className="btn-edit-inline"
                                onClick={handleEditUser}
                                aria-label="Edit employee name"
                            >
                                ✏️
                            </button>
                        )}
                    </div>
                    <p className="profile-subtitle">
                        Review available holiday periods, balances, and requests awaiting a decision.
                    </p>
                </header>

                {/* 1. Pending Vacation Requests Panel */}
                {!isSystemOwner && (
                    <RequestsPanel
                        requests={requests}
                        onApprove={handleApprove}
                        onReject={handleReject}
                    />
                )}

                {/* 2. Available Holiday Periods Section */}
                <section className="profile-section" aria-label="Available holiday periods">
                    <div className="section-title-row">
                        <span className="section-eyebrow">VACATION BANK</span>
                        <div className="section-heading-with-actions">
                            <h2 className="section-title">Available holiday periods</h2>
                            {!isSystemOwner && (
                                <button
                                    type="button"
                                    className="btn-edit-inline"
                                    onClick={() => setIsTransferModalOpen(true)}
                                    aria-label="Transfer vacation days"
                                >
                                    ✏️
                                </button>
                            )}
                        </div>
                    </div>

                    {loadingPeriods && <p>Loading Holiday Periods...</p>}
                    {!loadingPeriods && periods.length === 0 && <p>No holiday periods found.</p>}

                    <div className="cards-three-grid">
                        {periods.map((period) => (
                            <HolidayCard
                                key={period.id}
                                periodRange={period.periodRange}
                                type={period.type}
                                expiration={period.expiration}
                                hoursAvailable={period.hoursAvailable}
                                totalAccruedHours={period.totalAccruedHours}
                                transferredHours={period.transferredHours}
                                usedHours={period.usedHours}
                            />
                        ))}
                    </div>
                </section>

                {/* 3. Contracts Section */}
                <section className="profile-section" aria-label="Contracts">
                    <div className="section-title-row">
                        <span className="section-eyebrow">EMPLOYMENT</span>
                        <div className="section-heading-with-actions">
                            <h2 className="section-title">Contracts</h2>
                            {isSystemOwner && (
                                <button
                                    type="button"
                                    className="btn-add-circle"
                                    onClick={handleOpenAddContract}
                                    aria-label="Add contract"
                                >
                                    +
                                </button>
                            )}
                        </div>
                    </div>

                    {loadingContracts && <p>Loading contracts...</p>}
                    {!loadingContracts && contracts.length === 0 && <p>No contracts</p>}

                    <div className="cards-three-grid">
                        {contracts.map((contract) => (
                            <ContractCard
                                key={contract.id}
                                contract={contract}
                                onEdit={isSystemOwner ? handleOpenEditContract : undefined}
                                onDelete={isSystemOwner ? handleDeleteContract : undefined}
                            />
                        ))}
                    </div>
                </section>
            </main>

            {isSystemOwner && (
                <UserModal
                    isOpen={isModalOpen}
                    userToEdit={userToEdit}
                    onClose={() => setIsModalOpen(false)}
                    onSave={handleSaveUser}
                    onDeactivate={handleDeactivateUser}
                />
            )}

            {!isSystemOwner && (
                <TransferVacationModal
                    isOpen={isTransferModalOpen}
                    periods={periods}
                    fte={currentFte}
                    onClose={() => setIsTransferModalOpen(false)}
                    onTransfer={handleTransferHours}
                />
            )}

            {isSystemOwner && (
                <ContractModal
                    isOpen={isContractModalOpen}
                    contractToEdit={contractToEdit}
                    onClose={() => {
                        setIsContractModalOpen(false);
                        setContractToEdit(null);
                    }}
                    onSave={handleSaveContract}
                />
            )}
        </div>
    );
}