import { useCallback, useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { VacationRowCard, type VacationItemDto } from '../components/VacationRowCard';
import { MyApi, showApiError } from '../api/client';
import '../css/view.css';

function getLocalTodayStr(): string {
    const now = new Date();
    const year = now.getFullYear();
    const month = String(now.getMonth() + 1).padStart(2, '0');
    const day = String(now.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
}

function parseDateOnly(dateStr?: string): Date | null {
    if (!dateStr) return null;
    const [year, month, day] = dateStr.split('-').map(Number);
    if (!year || !month || !day) return null;
    return new Date(year, month - 1, day);
}

function formatFullDate(date: Date): string {
    return date.toLocaleDateString('en-GB', {
        weekday: 'long',
        day: 'numeric',
        month: 'short',
        year: 'numeric',
    });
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

function mapStatus(
    rawStatus: string | number | undefined,
    startDateStr?: string,
    endDateStr?: string
): { status: VacationItemDto['status']; statusLabel: string; canCancel: boolean } {
    const normalized = String(rawStatus ?? 'Pending');
    const todayStr = getLocalTodayStr();

    if (normalized === 'Approved' || normalized === '1') {
        const isPast = Boolean(endDateStr && endDateStr < todayStr);
        const isFuture = Boolean(startDateStr && startDateStr > todayStr);
        return isPast
            ? { status: 'completed', statusLabel: 'Completed', canCancel: false }
            : { status: 'upcoming', statusLabel: 'Upcoming', canCancel: isFuture };
    }

    if (normalized === 'Rejected' || normalized === '2') {
        return { status: 'rejected', statusLabel: 'Rejected', canCancel: false };
    }

    if (normalized === 'Cancelled' || normalized === '4') {
        return { status: 'rejected', statusLabel: 'Cancelled', canCancel: false };
    }

    if (normalized === 'CancellationRequested' || normalized === '3') {
        return { status: 'pending', statusLabel: 'Cancellation Pending', canCancel: false };
    }

    return { status: 'pending', statusLabel: 'Pending Approval', canCancel: true };
}

export function MyVacationsView() {
    const navigate = useNavigate();
    const [vacations, setVacations] = useState<VacationItemDto[]>([]);
    const [loading, setLoading] = useState(true);
    const [cancellingId, setCancellingId] = useState<string | null>(null);

    const loadVacations = useCallback(async () => {
        try {
            setLoading(true);
            const balanceRes = await MyApi.api.holidayGetBalance();
            const currentUserId = balanceRes.data?.userId;

            const requestsRes = await MyApi.api.holidayGetRequests(
                currentUserId ? { userId: currentUserId } : undefined
            );

            const periodTitles = new Map<string, string>();
            for (const p of balanceRes.data?.periods ?? []) {
                if (p.periodId) {
                    periodTitles.set(p.periodId, p.agreementTitle ?? 'Holiday Request');
                }
            }

            const ownRequests = currentUserId
                ? (requestsRes.data ?? []).filter((req) => req.userId === currentUserId)
                : [];

            const mapped = ownRequests.map((req): VacationItemDto => {
                const start = parseDateOnly(req.startDate);
                const end = parseDateOnly(req.endDate);

                const monthShort = start
                    ? start.toLocaleDateString('en-US', { month: 'short' }).toUpperCase()
                    : '---';

                let daySpan = '';
                if (start && end) {
                    if (start.getTime() === end.getTime()) {
                        daySpan = `${start.getDate()}`;
                    } else if (start.getMonth() === end.getMonth()) {
                        daySpan = `${start.getDate()}–${end.getDate()}`;
                    } else {
                        const endMonth = end.toLocaleDateString('en-US', { month: 'short' });
                        daySpan = `${start.getDate()}–${end.getDate()} ${endMonth}`;
                    }
                }

                const dateDetail =
                    start && end
                        ? `${formatFullDate(start)} – ${formatFullDate(end)}`
                        : `${req.startDate ?? ''} – ${req.endDate ?? ''}`;

                const durationDays =
                    start && end
                        ? countWeekdays(start, end)
                        : Math.max(1, Math.round((req.hoursDeducted ?? 0) / 7.4));

                const { status, statusLabel, canCancel } = mapStatus(
                    req.status,
                    req.startDate,
                    req.endDate
                );

                return {
                    id: req.id ?? '',
                    monthShort,
                    daySpan,
                    title:
                        (req.balanceId && periodTitles.get(req.balanceId)) ||
                        'Holiday Request',
                    dateDetail,
                    durationDays,
                    hours: Math.round((req.hoursDeducted ?? 0) * 100) / 100,
                    status,
                    statusLabel,
                    canCancel,
                };
            });

            setVacations(mapped);
        } catch (err) {
            showApiError(err, 'Failed to load your holiday requests.');
        } finally {
            setLoading(false);
        }
    }, []);

    useEffect(() => {
        loadVacations();
    }, [loadVacations]);

    const handleCancelRequest = async (requestId: string) => {
        if (!window.confirm('Are you sure you want to cancel this holiday request?')) {
            return;
        }
        try {
            setCancellingId(requestId);
            await MyApi.api.holidayCancelRequest(requestId);
            await loadVacations();
        } catch (err) {
            showApiError(err, 'Failed to cancel holiday request.');
        } finally {
            setCancellingId(null);
        }
    };

    return (
        <div className="vacations-page-wrapper">
            <main className="vacations-container">
                <button
                    type="button"
                    className="back-nav-btn"
                    onClick={() => navigate('/')}
                >
                    ‹ HOLIDAY OVERVIEW
                </button>

                <div className="vacations-header-row">
                    <div>
                        <span className="vacations-eyebrow">YOUR TIME AWAY</span>
                        <h1 className="vacations-title">My vacations</h1>
                        <p className="vacations-subtitle">
                            Review your previous vacations, upcoming time off, and requests in progress.
                        </p>
                    </div>

                    <button
                        type="button"
                        className="btn-book-action"
                        onClick={() => navigate('/book')}
                    >
                        <i className="btn-icon icon-calendar-add" aria-hidden="true" />
                        <span>BOOK VACATION</span>
                    </button>
                </div>

                <section className="vacations-list" aria-label="Vacation entries">
                    {loading && <p>Loading your holiday requests...</p>}
                    {!loading && vacations.length === 0 && (
                        <p>You have not submitted any vacation requests yet.</p>
                    )}
                    {vacations.map((item) => (
                        <VacationRowCard
                            key={item.id}
                            item={item}
                            onCancel={handleCancelRequest}
                            isCancelling={cancellingId === item.id}
                        />
                    ))}
                </section>
            </main>
        </div>
    );
}