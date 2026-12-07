import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { CalendarMonth } from '../components/CalendarMonth';
import { MyApi, showApiError } from '../api/client';
import '../css/bookVacationView.css';

interface AllocationPeriod {
    id: string;
    name: string;
    type: string;
    availableHours: number;
    selectedHours: number;
    isSelected: boolean;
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

export function BookVacationView() {
    const navigate = useNavigate();

    // Clear initial selection so user starts fresh (or set to new Date())
    const [startDate, setStartDate] = useState<Date | null>(null);
    const [endDate, setEndDate] = useState<Date | null>(null);
    const [periods, setPeriods] = useState<AllocationPeriod[]>([]);
    const [loading, setLoading] = useState(true);

    const [startViewDate, setStartViewDate] = useState<Date>(() => {
        const now = new Date();
        return new Date(now.getFullYear(), now.getMonth(), 1);
    });

    const [endViewDate, setEndViewDate] = useState<Date>(() => {
        const now = new Date();
        return new Date(now.getFullYear(), now.getMonth(), 1);
    });

    // Independent navigation handlers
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
        async function loadPeriods() {
            try {
                setLoading(true);
                const res = await MyApi.api.holidayGetBalance();
                const fetched = (res.data?.periods ?? []).map((p): AllocationPeriod => ({
                    id: p.periodId ?? '',
                    name: formatPeriodRange(p.earningStart, p.earningEnd),
                    type: p.agreementTitle ?? 'Vacation Agreement',
                    availableHours: p.totalAccruedHours ?? 0,
                    selectedHours: 0,
                    isSelected: false,
                }));
                setPeriods(fetched);
            } catch (err) {
                showApiError(err, 'Failed to load holiday periods.');
            } finally {
                setLoading(false);
            }
        }

        loadPeriods();
    }, []);

    const handleDateSelect = (date: Date) => {
        if (!startDate || (startDate && endDate)) {
            setStartDate(date);
            setEndDate(null);
        } else if (startDate && !endDate) {
            if (date < startDate) {
                setStartDate(date);
            } else {
                setEndDate(date);
            }
        }
    };

    const handleToggleSelect = (id: string) => {
        setPeriods((prev) =>
            prev.map((p) => (p.id === id ? { ...p, isSelected: !p.isSelected } : p))
        );
    };

    const handleHourChange = (id: string, delta: number) => {
        setPeriods((prev) =>
            prev.map((p) => {
                if (p.id !== id) return p;
                const newHours = Math.max(0, Math.min(p.availableHours, p.selectedHours + delta));
                return { ...p, selectedHours: newHours, isSelected: newHours > 0 ? true : p.isSelected };
            })
        );
    };

    const totalCoveredHours = periods
        .filter((p) => p.isSelected)
        .reduce((sum, p) => sum + p.selectedHours, 0);

    const handleSubmitRequest = () => {
        alert(`Request submitted for ${totalCoveredHours} hours across selected periods!`);
        navigate('/my-vacations');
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
                        Select your vacation dates and allocate your available holiday hours across active periods.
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

                {/* Section 2: Allocate Holiday Hours */}
                <section className="booking-section" aria-label="Period hours allocation">
                    <div className="balance-section-header">
                        <h2 className="section-number-title">2. Allocate Holiday Hours</h2>
                        <span className="balance-helper-text">Select one or more periods to cover your requested days.</span>
                    </div>

                    {loading && <p>Loading your available periods...</p>}
                    {!loading && periods.length === 0 && <p>No active holiday periods found to allocate.</p>}

                    <div className="balance-rows-list">
                        {periods.map((period) => (
                            <div
                                key={period.id}
                                className={`allocation-card ${period.isSelected ? 'selected' : ''}`}
                            >
                                <div className="allocation-left">
                                    <label className="allocation-checkbox-label">
                                        <input
                                            type="checkbox"
                                            className="allocation-native-checkbox"
                                            checked={period.isSelected}
                                            onChange={() => handleToggleSelect(period.id)}
                                        />
                                        <span className="allocation-custom-checkbox">
                                            <span className="icon-check" />
                                        </span>
                                    </label>

                                    <div className="allocation-info">
                                        <div className="period-tags-row">
                                            <span className="allocation-period-range">{period.name}</span>
                                            <span className="allocation-type-badge">{period.type}</span>
                                        </div>
                                        <span className="allocation-available-text">
                                            {period.availableHours} hours available
                                        </span>
                                    </div>
                                </div>

                                <div className="allocation-right">
                                    <div className="allocation-stepper-group">
                                        <div className="stepper-box">
                                            <button
                                                type="button"
                                                className="stepper-action-btn"
                                                onClick={() => handleHourChange(period.id, -1)}
                                                disabled={!period.isSelected || period.selectedHours <= 0}
                                                aria-label="Decrease hours"
                                            >
                                                −
                                            </button>
                                            <span className="stepper-counter">{period.selectedHours}h</span>
                                            <button
                                                type="button"
                                                className="stepper-action-btn"
                                                onClick={() => handleHourChange(period.id, 1)}
                                                disabled={!period.isSelected || period.selectedHours >= period.availableHours}
                                                aria-label="Increase hours"
                                            >
                                                +
                                            </button>
                                        </div>
                                    </div>
                                </div>
                            </div>
                        ))}
                    </div>

                    {/* Allocation Summary Status Bar */}
                    <div className="allocation-status-bar">
                        <div className="allocation-status-metric">
                            <span className="status-label">TOTAL HOURS ALLOCATED</span>
                            <span className="status-value highlight">{totalCoveredHours} hrs</span>
                        </div>
                        <div className="allocation-status-metric">
                            <span className="status-label">VACATION DAYS</span>
                            <span className="status-value">5 days</span>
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
                            disabled={totalCoveredHours === 0}
                        >
                            <span>✓</span>
                            <span>SUBMIT VACATION REQUEST</span>
                        </button>
                    </div>
                </section>
            </main>
        </div>
    );
}