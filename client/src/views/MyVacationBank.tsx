import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { HolidayCard } from '../components/HolidayCard';
import { MyApi, showApiError } from '../api/client';
import '../css/view.css';

interface HolidayPeriodDto {
    id: string;
    periodRange: string;
    type: string;
    expiration: string;
    totalAccruedHours: number;
    transferredHours: number;
    usedHours: number;
    hoursAvailable: number;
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

export function MyVacationBank() {
    const navigate = useNavigate();
    const [periods, setPeriods] = useState<HolidayPeriodDto[]>([]);
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        async function loadBalance() {
            try {
                setLoading(true);
                const res = await MyApi.api.holidayGetBalance();
                const mapped = (res.data?.periods ?? []).map((p): HolidayPeriodDto => ({
                    id: p.periodId ?? '',
                    periodRange: formatPeriodRange(p.earningStart, p.earningEnd),
                    type: p.agreementTitle ?? 'Vacation Agreement',
                    expiration: formatMonthYear(p.usageEnd),
                    totalAccruedHours: p.totalAccruedHours ?? 0,
                    transferredHours: p.transferredHours ?? 0,
                    usedHours: p.usedHours ?? 0,
                    hoursAvailable: p.availableHours ?? 0,
                }));
                setPeriods(mapped);
            } catch (err) {
                showApiError(err, 'Failed to load your holiday balance.');
            } finally {
                setLoading(false);
            }
        }

        loadBalance();
    }, []);

    return (
        <div className="bank-page-wrapper">
            <main className="bank-content-container">
                <header className="bank-header">
                    <span className="bank-eyebrow">TIME AWAY, MADE SIMPLE</span>
                    <h1 className="bank-title">Your Holiday Overview</h1>
                    <p className="bank-subtitle">
                        Here you can see your available holiday periods and remaining balance.
                    </p>
                </header>

                <section className="bank-grid" aria-label="Holiday periods">
                    {loading && <p>Loading your holiday balances...</p>}
                    {!loading && periods.length === 0 && <p>No active holiday periods found.</p>}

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
                </section>

                <div className="bank-actions">
                    <button
                        type="button"
                        className="btn-book-vacation"
                        onClick={() => navigate('/book')}
                    >
                        <i className="btn-icon icon-calendar-add" aria-hidden="true" />
                        <span>BOOK VACATION</span>
                    </button>
                </div>
            </main>
        </div>
    );
}