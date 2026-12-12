import { useState, type FormEvent } from 'react';
import { MyApi, showApiError } from '../api/client';
import type { ClosedDayDto } from '../api/Api';
import '../css/view.css';

interface ClosedDaysCardProps {
    closedDays?: ClosedDayDto[];
    loading?: boolean;
    onRefresh?: () => void;
}

export function ClosedDaysCard({ closedDays = [], loading = false, onRefresh }: ClosedDaysCardProps) {
    const [syncYear, setSyncYear] = useState<string>(String(new Date().getFullYear()));
    const [isSyncing, setIsSyncing] = useState(false);

    const [manualName, setManualName] = useState('');
    const [manualDate, setManualDate] = useState('');
    const [isAdding, setIsAdding] = useState(false);

    const [editingId, setEditingId] = useState<string | null>(null);
    const [editName, setEditName] = useState('');
    const [editDate, setEditDate] = useState('');
    const [isUpdating, setIsUpdating] = useState(false);

    const handleSyncHolidays = async () => {
        const yearNum = parseInt(syncYear, 10);
        if (!yearNum || yearNum < 2000 || yearNum > 2100) {
            alert('Please enter a valid 4-digit year.');
            return;
        }

        try {
            setIsSyncing(true);
            const res = await MyApi.api.presetsSyncHolidays({ year: yearNum, countryCode: 'DK' });
            alert(`Synchronized ${res.data} Danish bank holidays for ${yearNum}.`);
            onRefresh?.();
        } catch (err) {
            showApiError(err, 'Holiday sync failed.');
        } finally {
            setIsSyncing(false);
        }
    };

    const handleCreateManualDay = async (e: FormEvent) => {
        e.preventDefault();
        if (!manualName.trim() || !manualDate) return;

        try {
            setIsAdding(true);
            await MyApi.api.presetsCreateClosedDay({
                name: manualName.trim(),
                date: manualDate,
            });
            setManualName('');
            setManualDate('');
            onRefresh?.();
        } catch (err) {
            showApiError(err, 'Failed to add closed day.');
        } finally {
            setIsAdding(false);
        }
    };

    const handleStartEdit = (day: ClosedDayDto) => {
        if (!day.id) return;
        setEditingId(day.id);
        setEditName(day.name ?? '');
        setEditDate(day.date ?? '');
    };

    const handleCancelEdit = () => {
        setEditingId(null);
        setEditName('');
        setEditDate('');
    };

    const handleSaveEdit = async (id?: string) => {
        if (!id || !editName.trim() || !editDate || isUpdating) return;

        try {
            setIsUpdating(true);
            await MyApi.api.presetsUpdateClosedDay(
                {
                    name: editName.trim(),
                    date: editDate,
                },
                { id }
            );
            handleCancelEdit();
            onRefresh?.();
        } catch (err) {
            showApiError(err, 'Failed to update closed day.');
        } finally {
            setIsUpdating(false);
        }
    };

    const handleDeleteClosedDay = async (id?: string) => {
        if (!id) return;
        try {
            await MyApi.api.presetsDeleteClosedDay({ id });
            if (editingId === id) {
                handleCancelEdit();
            }
            onRefresh?.();
        } catch (err) {
            showApiError(err, 'Failed to delete closed day.');
        }
    };

    return (
        <article className="holiday-card">
            <div className="holiday-card-header">
                <span className="holiday-card-label">CALENDAR & CLOSURES</span>
                <h3 className="holiday-card-title">Public Holidays & Days Off</h3>
            </div>

            <div className="holiday-card-body">
                <div className="metric-row">
                    <span className="card-icon icon-calendar-event" />
                    <div className="metric-details">
                        <span className="metric-label">SYNC DANISH HOLIDAYS (NAGER API)</span>
                        <div className="form-row">
                            <input
                                type="text"
                                className="field-input"
                                value={syncYear}
                                onChange={(e) => setSyncYear(e.target.value)}
                                placeholder="Year (e.g. 2026)"
                            />
                            <button
                                type="button"
                                className="btn-book-action"
                                onClick={handleSyncHolidays}
                                disabled={isSyncing}
                            >
                                {isSyncing ? 'Syncing...' : 'Sync DK Holidays'}
                            </button>
                        </div>
                    </div>
                </div>

                <div className="metric-row">
                    <span className="card-icon icon-file-expiration" />
                    <div className="metric-details">
                        <span className="metric-label">ADD COMPANY-SPECIFIC DAY OFF</span>
                        <form onSubmit={handleCreateManualDay} className="form-row">
                            <input
                                type="text"
                                className="field-input"
                                placeholder="Day name (e.g. 24 Dec / Constitution Day)"
                                value={manualName}
                                onChange={(e) => setManualName(e.target.value)}
                                required
                            />
                            <input
                                type="date"
                                className="field-input"
                                value={manualDate}
                                onChange={(e) => setManualDate(e.target.value)}
                                required
                            />
                            <button
                                type="submit"
                                className="btn-book-action"
                                disabled={isAdding}
                            >
                                {isAdding ? 'Adding...' : '＋ Add'}
                            </button>
                        </form>
                    </div>
                </div>

                <div className="metric-row">
                    <div className="metric-details">
                        <span className="metric-label">REGISTERED DAYS OFF ({closedDays.length})</span>
                        {loading ? (
                            <p>Loading days off...</p>
                        ) : closedDays.length === 0 ? (
                            <p>No days off registered yet. Sync Danish holidays above or add custom dates.</p>
                        ) : (
                            <div className="presets-card">
                                <table className="presets-table">
                                    <thead>
                                    <tr>
                                        <th>DATE</th>
                                        <th>NAME</th>
                                        <th>TYPE</th>
                                        <th>ACTION</th>
                                    </tr>
                                    </thead>
                                    <tbody>
                                    {closedDays.map((day) => {
                                        const isEditing = editingId === day.id;

                                        return (
                                            <tr key={day.id}>
                                                <td className="preset-label-cell">
                                                    {isEditing ? (
                                                        <input
                                                            type="date"
                                                            className="field-input"
                                                            value={editDate}
                                                            onChange={(e) => setEditDate(e.target.value)}
                                                            required
                                                        />
                                                    ) : (
                                                        day.date
                                                    )}
                                                </td>
                                                <td className="preset-value-cell">
                                                    {isEditing ? (
                                                        <input
                                                            type="text"
                                                            className="field-input"
                                                            value={editName}
                                                            onChange={(e) => setEditName(e.target.value)}
                                                            required
                                                        />
                                                    ) : (
                                                        day.name
                                                    )}
                                                </td>
                                                <td className="preset-value-cell">
                                                    {day.isManual ? 'Company Day Off' : 'Public Holiday'}
                                                </td>
                                                <td className="preset-action-cell">
                                                    {isEditing ? (
                                                        <>
                                                            <button
                                                                type="button"
                                                                className="btn-edit-contract"
                                                                onClick={() => handleSaveEdit(day.id)}
                                                                disabled={isUpdating || !editName.trim() || !editDate}
                                                                title="Save changes"
                                                                aria-label="Save changes"
                                                            >
                                                                ✓
                                                            </button>
                                                            <button
                                                                type="button"
                                                                className="btn-edit-contract"
                                                                onClick={handleCancelEdit}
                                                                disabled={isUpdating}
                                                                title="Cancel editing"
                                                                aria-label="Cancel editing"
                                                            >
                                                                ✕
                                                            </button>
                                                        </>
                                                    ) : (
                                                        <>
                                                            {day.isManual && (
                                                                <button
                                                                    type="button"
                                                                    className="btn-edit-contract"
                                                                    onClick={() => handleStartEdit(day)}
                                                                    title={`Edit ${day.name}`}
                                                                    aria-label={`Edit ${day.name}`}
                                                                >
                                                                    ✏️
                                                                </button>
                                                            )}
                                                            <button
                                                                type="button"
                                                                className="btn-edit-contract"
                                                                onClick={() => handleDeleteClosedDay(day.id)}
                                                                title={`Remove ${day.name}`}
                                                                aria-label={`Remove ${day.name}`}
                                                            >
                                                                🗑️
                                                            </button>
                                                        </>
                                                    )}
                                                </td>
                                            </tr>
                                        );
                                    })}
                                    </tbody>
                                </table>
                            </div>
                        )}
                    </div>
                </div>
            </div>
        </article>
    );
}