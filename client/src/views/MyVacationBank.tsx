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
    isProjected: boolean;
}

function toIsoDate(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
}

function formatFullDate(dateStr: string): string {
    const [year, month, day] = dateStr.split('-').map(Number);
    if (!year || !month || !day) return dateStr;
    return new Date(year, month - 1, day).toLocaleDateString('en-US', {
        month: 'long',
        day: 'numeric',
        year: 'numeric',
    });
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

    // Date bounds matching backend validation: [today, today + 2 years]
    const now = new Date();
    const todayIso = toIsoDate(now);

    const maxDate = new Date(now.getFullYear() + 2, now.getMonth(), now.getDate());
    const maxForecastIso = toIsoDate(maxDate);

    const defaultFuture = new Date(now.getFullYear(), now.getMonth() + 3, now.getDate());
    const defaultForecastIso = defaultFuture > maxDate ? maxForecastIso : toIsoDate(defaultFuture);

    const [isForecastMode, setIsForecastMode] = useState(false);
    const [forecastDate, setForecastDate] = useState<string>(defaultForecastIso);

    const activeAsOfDate = isForecastMode ? forecastDate : undefined;

    useEffect(() => {
        if (activeAsOfDate && (activeAsOfDate < todayIso || activeAsOfDate > maxForecastIso)) {
            return;
        }

        async function loadBalance() {
            try {
                setLoading(true);
                const res = await MyApi.api.holidayGetBalance(
                    activeAsOfDate ? { asOfDate: activeAsOfDate } : undefined
                );
                const mapped = (res.data?.periods ?? []).map((p): HolidayPeriodDto => ({
                    id: p.periodId ?? '',
                    periodRange: formatPeriodRange(p.earningStart, p.earningEnd),
                    type: p.agreementTitle ?? 'Vacation Agreement',
                    expiration: formatMonthYear(p.usageEnd),
                    totalAccruedHours: p.totalAccruedHours ?? 0,
                    transferredHours: p.transferredHours ?? 0,
                    usedHours: p.usedHours ?? 0,
                    hoursAvailable: p.availableHours ?? 0,
                    isProjected: p.isProjected ?? false,
                }));
                setPeriods(mapped);
            } catch (err) {
                showApiError(err, 'Failed to load your holiday balance.');
            } finally {
                setLoading(false);
            }
        }

        loadBalance();
    }, [activeAsOfDate, todayIso, maxForecastIso]);

    const handleToggleForecast = () => {
        if (isForecastMode) {
            setIsForecastMode(false);
        } else {
            if (!forecastDate || forecastDate < todayIso || forecastDate > maxForecastIso) {
                setForecastDate(defaultForecastIso);
            }
            setIsForecastMode(true);
        }
    };

    return (
        <div className="bank-page-wrapper">
            <main className="bank-content-container">
                <header className="bank-header">
                    <span className="bank-eyebrow">
                        {isForecastMode ? 'HOLIDAY BALANCE FORECAST' : 'TIME AWAY, MADE SIMPLE'}
                    </span>
                    <h1 className="bank-title">
                        {isForecastMode
                            ? `Projected Balance — ${formatFullDate(forecastDate)}`
                            : 'Your Holiday Overview'}
                    </h1>
                    <p className="bank-subtitle">
                        {isForecastMode
                            ? 'Estimated future accruals up to the selected date. Switch back to Today to book vacation.'
                            : 'Here you can see your available holiday periods and remaining balance.'}
                    </p>

                    <div
                        className="bank-forecast-controls"
                        style={{
                            display: 'flex',
                            alignItems: 'center',
                            gap: '0.75rem',
                            marginTop: '1rem',
                            flexWrap: 'wrap',
                        }}
                    >
                        <button
                            type="button"
                            className="btn-book-vacation"
                            onClick={handleToggleForecast}
                        >
                            <span>{isForecastMode ? 'SEE TODAY' : 'SEE FORECAST'}</span>
                        </button>

                        {isForecastMode && (
                            <label
                                style={{
                                    display: 'inline-flex',
                                    alignItems: 'center',
                                    gap: '0.5rem',
                                    fontSize: '0.9rem',
                                }}
                            >
                                <span>Forecast date:</span>
                                <input
                                    type="date"
                                    value={forecastDate}
                                    min={todayIso}
                                    max={maxForecastIso}
                                    onChange={(e) => {
                                        if (e.target.value) {
                                            setForecastDate(e.target.value);
                                        }
                                    }}
                                />
                            </label>
                        )}
                    </div>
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
                        disabled={isForecastMode}
                        title={
                            isForecastMode
                                ? 'Switch back to Today before booking vacation'
                                : undefined
                        }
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