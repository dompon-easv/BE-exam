export interface CalendarCell {
    date: Date;
    dayNumber: number;
    isCurrentMonth: boolean;
}

export function generateCalendarGrid(year: number, monthIndex: number): CalendarCell[] {
    const cells: CalendarCell[] = [];

    // Convert JS Sunday (0) to 6, and Monday (1) to 0 (Monday-first)
    const rawDay = new Date(year, monthIndex, 1).getDay();
    const firstDayOfWeek = (rawDay + 6) % 7; // 0 = Mon, 1 = Tue, ..., 6 = Sun

    const daysInMonth = new Date(year, monthIndex + 1, 0).getDate();
    const daysInPrevMonth = new Date(year, monthIndex, 0).getDate();

    // 1. Padding days from previous month
    for (let i = firstDayOfWeek - 1; i >= 0; i--) {
        const day = daysInPrevMonth - i;
        cells.push({
            date: new Date(year, monthIndex - 1, day),
            dayNumber: day,
            isCurrentMonth: false,
        });
    }

    // 2. Days of current month
    for (let day = 1; day <= daysInMonth; day++) {
        cells.push({
            date: new Date(year, monthIndex, day),
            dayNumber: day,
            isCurrentMonth: true,
        });
    }

    // 3. Trailing padding days from next month
    const totalSlots = cells.length > 35 ? 42 : 35;
    const remainingSlots = totalSlots - cells.length;
    for (let day = 1; day <= remainingSlots; day++) {
        cells.push({
            date: new Date(year, monthIndex + 1, day),
            dayNumber: day,
            isCurrentMonth: false,
        });
    }

    return cells;
}