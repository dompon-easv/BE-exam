import '../css/card.css';

interface HolidayCardProps {
    periodLabel?: string;
    periodRange: string;
    type: string;
    expiration: string;
    hoursAvailable: number;
    totalAccruedHours?: number;
    transferredHours?: number;
    usedHours?: number;
}

function formatHours(value: number): string {
    const rounded = Math.round(value * 100) / 100;
    return `${rounded}h`;
}

function formatSignedHours(value: number): string {
    const rounded = Math.round(value * 100) / 100;
    return rounded > 0 ? `+${rounded}h` : `${rounded}h`;
}

export function HolidayCard({
                                periodLabel = 'PERIOD',
                                periodRange,
                                type,
                                expiration,
                                hoursAvailable,
                                totalAccruedHours,
                                transferredHours = 0,
                                usedHours,
                            }: HolidayCardProps) {
    const hasBreakdown =
        totalAccruedHours !== undefined && usedHours !== undefined;
    return (
        <article className="holiday-card">
            <header className="holiday-card-header">
                <span className="holiday-card-label">{periodLabel}</span>
                <h3 className="holiday-card-title">{periodRange}</h3>
            </header>

            <div className="holiday-card-body">
                {/* Type */}
                <div className="metric-row">
                    <i className="card-icon icon-calendar-event" aria-hidden="true" />
                    <div className="metric-details">
                        <span className="metric-label">TYPE</span>
                        <span className="metric-value">{type}</span>
                    </div>
                </div>
                
                

                {/* Expiration */}
                <div className="metric-row">
                    <i className="card-icon icon-file-expiration" aria-hidden="true" />
                    <div className="metric-details">
                        <span className="metric-label">EXPIRATION</span>
                        <span className="metric-value">{expiration}</span>
                    </div>
                </div>

                {/* Transferred Hours (shown when a transfer exists on this period) */}
                {transferredHours !== 0 && (
                    <div className="metric-row">
                        <i className="card-icon icon-transfer" aria-hidden="true" />
                        <div className="metric-details">
                            <span className="metric-label">TRANSFERRED</span>
                            <span
                                className="metric-value"
                                style={{
                                    color: transferredHours > 0 ? '#15803d' : '#b45309',
                                }}
                            >
                                {formatSignedHours(transferredHours)}
                            </span>
                        </div>
                    </div>
                )}

                {/* Hours Available */}
                <div className="metric-row">
                    <i className="card-icon icon-clock-hours" aria-hidden="true" />
                    <div className="metric-details">
                        <span className="metric-label">HOURS AVAILABLE</span>
                        <span className="metric-value">{hoursAvailable}</span>
                    </div>
                </div>
            </div>
        </article>
    );
}