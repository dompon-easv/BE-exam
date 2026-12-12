import { useState, useEffect, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import { CalendarMonth } from '../components/CalendarMonth';
import { MyApi, showApiError } from '../api/client';
import type { ContractResponseDto } from '../api/Api';
import '../css/bookVacationView.css';

interface SelectablePeriod {
    id: string;
    name: string;
    type: string;
    usageStart?: string;
    usageEnd?: string;
    spendingWindow: string;
    availableHours: number;
}

interface WorkingDayItem {
    dateStr: string;
    hours: number;
}

interface PlannedRequestChunk {
    balanceId: string;
    periodName: string;
    startDate: string;
    endDate: string;
    workingDays: number;
    hours: number;
}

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

function formatDateOnly(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
}

function formatDisplayDate(date: Date): string {
    return date.toLocaleDateString('en-GB', {
        day: 'numeric',
        month: 'short',
        year: 'numeric',
    });
}

function formatIsoDisplay(dateStr: string): string {
    const [year, month, day] = dateStr.split('-').map(Number);
    if (!year || !month || !day) return dateStr;
    return formatDisplayDate(new Date(year, month - 1, day));
}

function buildWorkingDays(
    start: Date,
    end: Date,
    contracts: ContractResponseDto[],
    closedDates: Set<string>
): WorkingDayItem[] {
    const days: WorkingDayItem[] = [];
    const cursor = new Date(start.getFullYear(), start.getMonth(), start.getDate());
    const last = new Date(end.getFullYear(), end.getMonth(), end.getDate());

    while (cursor <= last) {
        const dateStr = formatDateOnly(cursor);
        const jsDay = cursor.getDay();

        if (!closedDates.has(dateStr)) {
            const isoWeekday = jsDay === 0 ? 7 : jsDay; // 1 = Mon ... 7 = Sun

            const activeContract = contracts.find(
                (c) =>
                    (!c.validFrom || c.validFrom <= dateStr) &&
                    (!c.validTo || c.validTo >= dateStr)
            );

            let hours = 0;
            if (activeContract?.workSchedules && activeContract.workSchedules.length > 0) {
                hours =
                    activeContract.workSchedules.find((ws) => ws.weekday === isoWeekday)?.hours ?? 0;
            } else if (jsDay !== 0 && jsDay !== 6) {
                hours = 7.4 * (activeContract?.fte ?? 1);
            }

            if (hours > 0) {
                days.push({ dateStr, hours });
            }
        }

        cursor.setDate(cursor.getDate() + 1);
    }

    return days;
}

function getOneWeekHours(
    contracts: ContractResponseDto[],
    dateStr?: string
): number {
    const activeContract = dateStr
        ? contracts.find(
        (c) =>
            (!c.validFrom || c.validFrom <= dateStr) &&
            (!c.validTo || c.validTo >= dateStr)
    ) ?? contracts[0]
        : contracts[0];

    if (activeContract?.workSchedules && activeContract.workSchedules.length > 0) {
        const weeklySum = activeContract.workSchedules.reduce(
            (sum, ws) => sum + (ws.hours ?? 0),
            0
        );
        if (weeklySum > 0) return Math.round(weeklySum * 100) / 100;
    }

    return Math.round(37 * (activeContract?.fte ?? 1) * 100) / 100;
}

function isHolidayAct(periodType: string): boolean {
    return periodType.trim().toLowerCase() === 'the holiday act';
}

function planSplitRequests(
    workingDays: WorkingDayItem[],
    selectedPeriods: SelectablePeriod[],
    contracts: ContractResponseDto[]
): { chunks: PlannedRequestChunk[]; uncoveredDays: WorkingDayItem[] } {
    let dayIndex = 0;
    const chunks: PlannedRequestChunk[] = [];

    for (const period of selectedPeriods) {
        const refDate = workingDays[dayIndex]?.dateStr ?? period.usageStart;
        const advanceAllowance = isHolidayAct(period.type)
            ? getOneWeekHours(contracts, refDate)
            : 0;

        let remaining = period.availableHours + advanceAllowance;
        let chunkStart: string | null = null;
        let chunkEnd: string | null = null;
        let chunkHours = 0;
        let chunkDays = 0;

        while (dayIndex < workingDays.length) {
            const day = workingDays[dayIndex];
            if (!day) break;
            const inSpendingWindow =
                (!period.usageStart || day.dateStr >= period.usageStart) &&
                (!period.usageEnd || day.dateStr <= period.usageEnd);

            if (!inSpendingWindow || remaining + 1e-6 < day.hours) {
                break;
            }

            if (!chunkStart) chunkStart = day.dateStr;
            chunkEnd = day.dateStr;
            chunkHours += day.hours;
            chunkDays += 1;
            remaining -= day.hours;
            dayIndex += 1;
        }

        if (chunkDays > 0 && chunkStart && chunkEnd) {
            chunks.push({
                balanceId: period.id,
                periodName: period.name,
                startDate: chunkStart,
                endDate: chunkEnd,
                workingDays: chunkDays,
                hours: Math.round(chunkHours * 100) / 100,
            });
        }
    }

    return {
        chunks,
        uncoveredDays: workingDays.slice(dayIndex),
    };
}

export function BookVacationView() {
    const navigate = useNavigate();

    const [startDate, setStartDate] = useState<Date | null>(null);
    const [endDate, setEndDate] = useState<Date | null>(null);
    const [periods, setPeriods] = useState<SelectablePeriod[]>([]);
    const [contracts, setContracts] = useState<ContractResponseDto[]>([]);
    const [closedDates, setClosedDates] = useState<Set<string>>(() => new Set());
    const [selectedPeriodIds, setSelectedPeriodIds] = useState<string[]>([]);
    const [loading, setLoading] = useState(true);
    const [submitting, setSubmitting] = useState(false);

    const [startViewDate, setStartViewDate] = useState<Date>(() => {
        const now = new Date();
        return new Date(now.getFullYear(), now.getMonth(), 1);
    });

    const [endViewDate, setEndViewDate] = useState<Date>(() => {
        const now = new Date();
        return new Date(now.getFullYear(), now.getMonth(), 1);
    });

    const handleStartPrev = () => {
        setStartViewDate((prev) => new Date(prev.getFullYear(), prev.getMonth() - 1, 1));
    };
    const handleStartNext = () => {
        setStartViewDate((prev) => new Date(prev.getFullYear(), prev.getMonth() + 1, 1));
    };

    const handleEndPrev = () => {
        setEndViewDate((prev) => new Date(prev.getFullYear(), prev.getMonth() - 1, 1));
    };
    const handleEndNext = () => {
        setEndViewDate((prev) => new Date(prev.getFullYear(), prev.getMonth() + 1, 1));
    };

    useEffect(() => {
        async function loadData() {
            try {
                setLoading(true);
                const [balanceRes, closedRes] = await Promise.all([
                    MyApi.api.holidayGetBalance(),
                    MyApi.api.presetsGetClosedDays().catch(() => null),
                ]);

                const closedSet = new Set(
                    (closedRes?.data ?? [])
                        .map((d) => d.date)
                        .filter((d): d is string => Boolean(d))
                );
                setClosedDates(closedSet);

                const userId = balanceRes.data?.userId;
                const contractsRes = await MyApi.api
                    .contractsGetContracts(userId ? { userId } : undefined)
                    .catch(() => null);
                setContracts(contractsRes?.data ?? []);

                const fetched = (balanceRes.data?.periods ?? []).map((p): SelectablePeriod => ({
                    id: p.periodId ?? '',
                    name: formatPeriodRange(p.earningStart, p.earningEnd),
                    type: p.agreementTitle ?? 'Vacation Agreement',
                    usageStart: p.usageStart,
                    usageEnd: p.usageEnd,
                    spendingWindow:
                        p.usageStart && p.usageEnd
                            ? `${p.usageStart} to ${p.usageEnd}`
                            : '',
                    availableHours: Math.round((p.availableHours ?? 0) * 100) / 100,
                }));
                setPeriods(fetched);

                const defaultPeriod =
                    fetched.find((p) => p.availableHours > 0) ?? fetched[0];
                if (defaultPeriod) {
                    setSelectedPeriodIds([defaultPeriod.id]);
                }
            } catch (err) {
                showApiError(err, 'Failed to load holiday periods.');
            } finally {
                setLoading(false);
            }
        }

        loadData();
    }, []);

    const handleDateSelect = (date: Date) => {
        if (!startDate || (startDate && endDate)) {
            setStartDate(date);
            setEndDate(null);
        } else if (startDate && !endDate) {
            if (date < startDate) {
                setEndDate(startDate);
                setStartDate(date);
            } else {
                setEndDate(date);
            }
        }
    };

    const handleTogglePeriod = (id: string) => {
        setSelectedPeriodIds((prev) =>
            prev.includes(id) ? prev.filter((item) => item !== id) : [...prev, id]
        );
    };

    const effectiveEndDate = endDate ?? startDate;

    const workingDays = useMemo(() => {
        if (!startDate || !effectiveEndDate) return [];
        return buildWorkingDays(startDate, effectiveEndDate, contracts, closedDates);
    }, [startDate, effectiveEndDate, contracts, closedDates]);

    const vacationDays = workingDays.length;
    const estimatedHours = useMemo(
        () =>
            Math.round(
                workingDays.reduce((sum, d) => sum + d.hours, 0) * 100
            ) / 100,
        [workingDays]
    );

    const orderedSelectedPeriods = useMemo(
        () =>
            selectedPeriodIds
                .map((id) => periods.find((p) => p.id === id))
                .filter((p): p is SelectablePeriod => Boolean(p)),
        [selectedPeriodIds, periods]
    );

    const { chunks, uncoveredDays } = useMemo(
        () => planSplitRequests(workingDays, orderedSelectedPeriods, contracts),
        [workingDays, orderedSelectedPeriods, contracts]
    );

    const allocationByPeriodId = useMemo(() => {
        const map = new Map<string, PlannedRequestChunk>();
        for (const chunk of chunks) {
            map.set(chunk.balanceId, chunk);
        }
        return map;
    }, [chunks]);

    const missingHours = useMemo(
        () =>
            Math.round(
                uncoveredDays.reduce((sum, d) => sum + d.hours, 0) * 100
            ) / 100,
        [uncoveredDays]
    );

    const hasInsufficientCoverage =
        vacationDays > 0 && (selectedPeriodIds.length === 0 || uncoveredDays.length > 0);

    const usesAdvanceHours = useMemo(
        () =>
            !hasInsufficientCoverage &&
            chunks.some((c) => {
                const period = periods.find((p) => p.id === c.balanceId);
                return period && c.hours > period.availableHours + 1e-6;
            }),
        [hasInsufficientCoverage, chunks, periods]
    );

    const handleSubmitRequest = async () => {
        if (
            !startDate ||
            !effectiveEndDate ||
            chunks.length === 0 ||
            hasInsufficientCoverage ||
            submitting
        ) {
            return;
        }

        try {
            setSubmitting(true);
            for (const chunk of chunks) {
                await MyApi.api.holidayCreateRequest({
                    balanceId: chunk.balanceId,
                    startDate: chunk.startDate,
                    endDate: chunk.endDate,
                });
            }
            navigate('/my-vacations');
        } catch (err) {
            showApiError(err, 'Failed to submit vacation request.');
        } finally {
            setSubmitting(false);
        }
    };

    return (
        <div className="book-vacation-wrapper">
            <main className="book-vacation-content">
                <button
                    type="button"
                    className="back-nav-btn"
                    onClick={() => navigate('/')}
                >
                    ‹ HOLIDAY OVERVIEW
                </button>

                <header className="book-vacation-header">
                    <span className="book-vacation-eyebrow">TIME AWAY, MADE SIMPLE</span>
                    <h1 className="book-vacation-title">Book Vacation</h1>
                    <p className="book-vacation-subtitle">
                        Select your vacation dates and choose one or more holiday periods to cover them.
                    </p>
                </header>

                {/* Section 1: Calendar View */}
                <section className="booking-section" aria-label="Vacation date selector">
                    <div className="calendars-row">
                        <CalendarMonth
                            cardTitle="Start Date"
                            year={startViewDate.getFullYear()}
                            monthIndex={startViewDate.getMonth()}
                            startDate={startDate}
                            endDate={endDate}
                            onSelectDate={handleDateSelect}
                            onPrevMonth={handleStartPrev}
                            onNextMonth={handleStartNext}
                        />
                        <CalendarMonth
                            cardTitle="End Date"
                            year={endViewDate.getFullYear()}
                            monthIndex={endViewDate.getMonth()}
                            startDate={startDate}
                            endDate={endDate}
                            onSelectDate={handleDateSelect}
                            onPrevMonth={handleEndPrev}
                            onNextMonth={handleEndNext}
                        />
                    </div>
                </section>

                {/* Section 2: Select Holiday Period */}
                <section className="booking-section" aria-label="Holiday period selection">
                    <div className="balance-section-header">
                        <h2 className="section-number-title">2. Select Holiday Period</h2>
                        <span className="balance-helper-text">
                            Select one or more periods in the order you want hours deducted.
                        </span>
                    </div>

                    {loading && <p>Loading your available periods...</p>}
                    {!loading && periods.length === 0 && (
                        <p>No active holiday periods found.</p>
                    )}

                    <div className="balance-rows-list">
                        {periods.map((period) => {
                            const isSelected = selectedPeriodIds.includes(period.id);
                            const allocatedChunk = allocationByPeriodId.get(period.id);

                            return (
                                <div
                                    key={period.id}
                                    className={`allocation-card ${isSelected ? 'selected' : ''}`}
                                    onClick={() => handleTogglePeriod(period.id)}
                                    style={{ cursor: 'pointer' }}
                                >
                                    <div className="allocation-left">
                                        <label
                                            className="allocation-checkbox-label"
                                            onClick={(e) => e.stopPropagation()}
                                        >
                                            <input
                                                type="checkbox"
                                                className="allocation-native-checkbox"
                                                checked={isSelected}
                                                onChange={() => handleTogglePeriod(period.id)}
                                            />
                                            <span className="allocation-custom-checkbox">
                                                <span className="icon-check" />
                                            </span>
                                        </label>

                                        <div className="allocation-info">
                                            <div className="period-tags-row">
                                                <span className="allocation-period-range">
                                                    {period.name}
                                                </span>
                                                <span className="allocation-type-badge">
                                                    {period.type}
                                                </span>
                                            </div>
                                            <span className="allocation-available-text">
                                                {period.availableHours} hours available
                                                {period.spendingWindow
                                                    ? ` • Valid ${period.spendingWindow}`
                                                    : ''}
                                                {isSelected && allocatedChunk
                                                    ? ` • Using ${allocatedChunk.hours} hrs (${allocatedChunk.workingDays}d)`
                                                    : ''}
                                            </span>
                                        </div>
                                    </div>
                                </div>
                            );
                        })}
                    </div>

                    {/* Split breakdown or shortfall notice */}
                    {chunks.length > 1 && !hasInsufficientCoverage && (
                        <p
                            className="balance-helper-text"
                            style={{ marginTop: '0.75rem' }}
                        >
                            Will submit {chunks.length} requests:{' '}
                            {chunks
                                .map(
                                    (c) =>
                                        `${formatIsoDisplay(c.startDate)} – ${formatIsoDisplay(c.endDate)} (${c.hours} hrs from ${c.periodName})`
                                )
                                .join(' + ')}
                        </p>
                    )}

                    {usesAdvanceHours && (
                        <p className="balance-helper-text">
                            Includes advance holiday hours under The Holiday Act (up to 1 week, subject to August 31 accrual validation).
                        </p>
                    )}

                    {hasInsufficientCoverage && (
                        <p
                            style={{
                                marginTop: '0.75rem',
                                color: '#b91c1c',
                                fontSize: '0.9rem',
                            }}
                        >
                            {selectedPeriodIds.length === 0
                                ? 'Select at least one holiday period to cover these dates.'
                                : `Selected periods do not cover ${uncoveredDays.length} working day(s) (${missingHours} hrs) — check an additional valid period or shorten your dates.`}
                        </p>
                    )}

                    {/* Summary Status Bar */}
                    <div className="allocation-status-bar">
                        <div className="allocation-status-metric">
                            <span className="status-label">SELECTED DATES</span>
                            <span className="status-value highlight">
                                {startDate && effectiveEndDate
                                    ? `${formatDisplayDate(startDate)} – ${formatDisplayDate(effectiveEndDate)}`
                                    : 'None selected'}
                            </span>
                        </div>
                        <div className="allocation-status-metric">
                            <span className="status-label">WORKING DAYS</span>
                            <span className="status-value">
                                {vacationDays} {vacationDays === 1 ? 'day' : 'days'}
                            </span>
                        </div>
                        <div className="allocation-status-metric">
                            <span className="status-label">HOURS REQUIRED</span>
                            <span className="status-value">
                                {startDate && effectiveEndDate ? `${estimatedHours} hrs` : '—'}
                            </span>
                        </div>
                    </div>

                    {/* Footer Actions */}
                    <div className="allocation-actions-row">
                        <button
                            type="button"
                            className="btn-action-cancel"
                            onClick={() => navigate('/')}
                        >
                            CANCEL
                        </button>
                        <button
                            type="button"
                            className="btn-action-submit"
                            onClick={handleSubmitRequest}
                            disabled={
                                submitting ||
                                !startDate ||
                                vacationDays === 0 ||
                                hasInsufficientCoverage
                            }
                        >
                            <span>✓</span>
                            <span>
                                {submitting
                                    ? 'SUBMITTING...'
                                    : chunks.length > 1
                                        ? `SUBMIT ${chunks.length} VACATION REQUESTS`
                                        : 'SUBMIT VACATION REQUEST'}
                            </span>
                        </button>
                    </div>
                </section>
            </main>
        </div>
    );
}