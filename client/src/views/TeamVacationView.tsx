import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { MyApi, showApiError } from '../api/client';
import { HolidayRequestStatus } from '../api/Api';
import '../css/teamVacation.css';

interface TooltipState {
    visible: boolean;
    x: number;
    y: number;
    dateLabel: string;
    statusText: string;
    names: string[];
}

const MONTH_NAMES = [
    'January', 'February', 'March', 'April', 'May', 'June',
    'July', 'August', 'September', 'October', 'November', 'December',
];

const DAYS = Array.from({ length: 31 }, (_, i) => i + 1);

function toDateKey(year: number, monthIndex: number, day: number): string {
    return `${year}-${String(monthIndex + 1).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
}

function isValidDate(year: number, monthIndex: number, day: number): boolean {
    const d = new Date(year, monthIndex, day);
    return d.getFullYear() === year && d.getMonth() === monthIndex && d.getDate() === day;
}

function isWeekend(year: number, monthIndex: number, day: number): boolean {
    const dow = new Date(year, monthIndex, day).getDay();
    return dow === 0 || dow === 6;
}

function expandDateRange(startStr?: string, endStr?: string): string[] {
    if (!startStr || !endStr) return [];
    const [sy, sm, sd] = startStr.split('-').map(Number);
    const [ey, em, ed] = endStr.split('-').map(Number);
    if (!sy || !sm || !sd || !ey || !em || !ed) return [];

    const dates: string[] = [];
    const cursor = new Date(sy, sm - 1, sd);
    const end = new Date(ey, em - 1, ed);

    while (cursor <= end) {
        dates.push(toDateKey(cursor.getFullYear(), cursor.getMonth(), cursor.getDate()));
        cursor.setDate(cursor.getDate() + 1);
    }
    return dates;
}

function isApprovedLeave(status?: HolidayRequestStatus | string | number): boolean {
    const value = String(status ?? '');
    return (
        value === HolidayRequestStatus.Approved ||
        value === '1' ||
        value === HolidayRequestStatus.CancellationRequested ||
        value === '3'
    );
}

export function TeamVacationOverviewView() {
    const navigate = useNavigate();

    const [selectedYear, setSelectedYear] = useState(() => new Date().getFullYear());
    const [loading, setLoading] = useState(true);
    const [vacationMap, setVacationMap] = useState<Record<string, string[]>>({});
    const [closedDates, setClosedDates] = useState<Set<string>>(() => new Set());

    const [tooltip, setTooltip] = useState<TooltipState>({
        visible: false,
        x: 0,
        y: 0,
        dateLabel: '',
        statusText: '',
        names: [],
    });

    useEffect(() => {
        async function loadData() {
            try {
                setLoading(true);
                const [usersRes, requestsRes, closedRes] = await Promise.all([
                    MyApi.api.userGetUsers(),
                    MyApi.api.holidayGetRequests(),
                    MyApi.api.presetsGetClosedDays().catch(() => null),
                ]);

                const userNames = new Map(
                    (usersRes.data ?? [])
                        .filter((u): u is typeof u & { id: string } => Boolean(u.id))
                        .map((u) => [
                            u.id,
                            `${u.firstName ?? ''} ${u.lastName ?? ''}`.trim() || u.email || 'Employee',
                        ])
                );

                const closedSet = new Set(
                    (closedRes?.data ?? [])
                        .map((d) => d.date)
                        .filter((d): d is string => Boolean(d))
                );
                setClosedDates(closedSet);

                const byDate = new Map<string, Set<string>>();
                for (const req of requestsRes.data ?? []) {
                    if (!isApprovedLeave(req.status)) continue;
                    const name = (req.userId && userNames.get(req.userId)) || 'Team Member';

                    for (const dateKey of expandDateRange(req.startDate, req.endDate)) {
                        const existing = byDate.get(dateKey) ?? new Set<string>();
                        existing.add(name);
                        byDate.set(dateKey, existing);
                    }
                }

                const mapped: Record<string, string[]> = {};
                byDate.forEach((names, key) => {
                    mapped[key] = Array.from(names).sort();
                });
                setVacationMap(mapped);
            } catch (err) {
                showApiError(err, 'Failed to load team vacation calendar.');
            } finally {
                setLoading(false);
            }
        }

        loadData();
    }, []);

    const handleCellMouseEnter = (
        e: React.MouseEvent<HTMLTableCellElement>,
        monthIndex: number,
        day: number
    ) => {
        if (!isValidDate(selectedYear, monthIndex, day)) return;

        const dateKey = toDateKey(selectedYear, monthIndex, day);
        const offDay = isWeekend(selectedYear, monthIndex, day) || closedDates.has(dateKey);
        const names = offDay ? [] : (vacationMap[dateKey] ?? []);
        const rect = e.currentTarget.getBoundingClientRect();

        let statusText = 'No team members on leave';
        if (offDay) statusText = 'Weekend / Closed day';
        else if (names.length > 0) {
            statusText = `${names.length} team member${names.length > 1 ? 's' : ''} on leave:`;
        }

        setTooltip({
            visible: true,
            x: rect.left + rect.width / 2,
            y: rect.top - 8,
            dateLabel: `${MONTH_NAMES[monthIndex] ?? ''} ${day}, ${selectedYear}`,
            statusText,
            names,
        });
    };

    return (
        <div className="team-vacation-wrapper">
            <main className="team-vacation-content">
                <button type="button" className="back-nav-btn" onClick={() => navigate('/')}>
                    ‹ HOLIDAY OVERVIEW
                </button>

                <header className="team-vacation-header">
                    <span className="team-vacation-eyebrow">TEAM CALENDAR</span>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                        <h1 className="team-vacation-title">Team Vacation Overview</h1>
                        <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                            <button type="button" className="back-nav-btn" onClick={() => setSelectedYear((y) => y - 1)}>
                                ‹
                            </button>
                            <strong>{selectedYear}</strong>
                            <button type="button" className="back-nav-btn" onClick={() => setSelectedYear((y) => y + 1)}>
                                ›
                            </button>
                        </div>
                    </div>
                    <p className="team-vacation-subtitle">
                        Annual heatmap showing overlapping team holidays and scheduled time off for {selectedYear}.
                    </p>
                </header>

                <div className="matrix-card">
                    {loading && <p>Loading team vacation schedule...</p>}

                    <div className="matrix-table-scroll">
                        <table className="annual-vacation-matrix">
                            <thead>
                            <tr>
                                <th className="month-col-header">MONTH</th>
                                {DAYS.map((d) => (
                                    <th key={d} className="day-col-header">{d}</th>
                                ))}
                            </tr>
                            </thead>
                            <tbody>
                            {MONTH_NAMES.map((month, monthIndex) => (
                                <tr key={month}>
                                    <td className="month-label-cell">{month}</td>
                                    {DAYS.map((day) => {
                                        const valid = isValidDate(selectedYear, monthIndex, day);
                                        const dateKey = toDateKey(selectedYear, monthIndex, day);
                                        const offDay =
                                            valid &&
                                            (isWeekend(selectedYear, monthIndex, day) ||
                                                closedDates.has(dateKey));
                                        const names = valid && !offDay ? (vacationMap[dateKey] ?? []) : [];
                                        const count = names.length;

                                        const intensityClass =
                                            count >= 3
                                                ? 'cell-high'
                                                : count === 2
                                                    ? 'cell-medium'
                                                    : count === 1
                                                        ? 'cell-low'
                                                        : 'cell-empty';

                                        const cellStyle = !valid
                                            ? { opacity: 0.2, pointerEvents: 'none' as const }
                                            : offDay
                                                ? { backgroundColor: '#efede8' }
                                                : undefined;

                                        return (
                                            <td
                                                key={day}
                                                className={`matrix-day-cell ${intensityClass}`}
                                                style={cellStyle}
                                                onMouseEnter={(e) => handleCellMouseEnter(e, monthIndex, day)}
                                                onMouseLeave={() =>
                                                    setTooltip((prev) => ({ ...prev, visible: false }))
                                                }
                                            >
                                                {count > 0 && <span className="cell-count">{count}</span>}
                                            </td>
                                        );
                                    })}
                                </tr>
                            ))}
                            </tbody>
                        </table>
                    </div>

                    <div className="matrix-legend-row">
                        <span className="legend-label">HEATMAP LEGEND:</span>
                        <div className="legend-item">
                            <span className="legend-swatch swatch-empty" />
                            <span>0 on leave</span>
                        </div>
                        <div className="legend-item">
                            <span className="legend-swatch swatch-low" />
                            <span>1 on leave</span>
                        </div>
                        <div className="legend-item">
                            <span className="legend-swatch swatch-medium" />
                            <span>2 on leave</span>
                        </div>
                        <div className="legend-item">
                            <span className="legend-swatch swatch-high" />
                            <span>3+ on leave</span>
                        </div>
                        <div className="legend-item">
                            <span className="legend-swatch" style={{ backgroundColor: '#efede8' }} />
                            <span>Weekend / Closed day</span>
                        </div>
                    </div>
                </div>

                {tooltip.visible && (
                    <div className="matrix-hover-tooltip" style={{ left: tooltip.x, top: tooltip.y }}>
                        <div className="tooltip-date">{tooltip.dateLabel}</div>
                        <div className="tooltip-status">
                            <span className={tooltip.names.length > 0 ? 'tooltip-count' : 'tooltip-empty'}>
                                {tooltip.statusText}
                            </span>
                            {tooltip.names.length > 0 && (
                                <ul className="tooltip-names-list">
                                    {tooltip.names.map((name) => (
                                        <li key={name}>{name}</li>
                                    ))}
                                </ul>
                            )}
                        </div>
                    </div>
                )}
            </main>
        </div>
    );
}