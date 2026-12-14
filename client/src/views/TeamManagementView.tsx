import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { UserCard, type UserDto } from '../components/UserCard';
import { UserModal } from '../components/UserModal.tsx';
import { MyApi, showApiError } from '@/api/client.ts';
import { Role } from '@/api/Api.ts';
import '../css/view.css';

interface ExpirablePeriod {
    availableHours?: number;
    usageEnd?: string;
}

function hasExpiringHolidays(periods: ExpirablePeriod[] = []): boolean {
    const now = new Date();
    const currentMonth = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;

    return periods.some(
        ({ availableHours = 0, usageEnd }) =>
            availableHours > 0 && Boolean(usageEnd?.startsWith(currentMonth))
    );
}

interface TeamManagementViewProps {
    role?: string;
}

export function TeamManagementView({ role }: TeamManagementViewProps) {
    const isSystemOwner = role === 'SystemOwner';
    const navigate = useNavigate();
    const [users, setUsers] = useState<UserDto[]>([]);
    const [isModalOpen, setIsModalOpen] = useState(false);
    const [userToEdit, setUserToEdit] = useState<UserDto | null>(null);

    const loadUsers = async () => {
        try {
            const [usersRes, requestsRes] = await Promise.all([
                MyApi.api.userGetUsers(),
                MyApi.api.holidayGetRequests(),
            ]);

            const rawUsers = usersRes.data ?? [];

            const balances = await Promise.all(
                rawUsers.map((u) =>
                    u.id ? MyApi.api.holidayGetBalance({ userId: u.id }).catch(() => null) : null
                )
            );

            const pendingByUser = new Map<string, number>();
            for (const req of requestsRes.data ?? []) {
                if (
                    req.userId &&
                    (String(req.status) === 'Pending' || String(req.status) === '0')
                ) {
                    pendingByUser.set(req.userId, (pendingByUser.get(req.userId) ?? 0) + 1);
                }
            }

            const mapped: UserDto[] = rawUsers.map((u, idx) => {
                const firstName = u.firstName || '';
                const lastName = u.lastName || '';
                const initials = `${firstName[0] || ''}${lastName[0] || ''}`.toUpperCase();

                return {
                    id: u.id || '',
                    firstName,
                    lastName,
                    email: u.email || '',
                    fullName: `${firstName} ${lastName}`.trim() || 'User',
                    initials: initials || 'U',
                    role: u.role || 'Employee',
                    pendingRequestsCount: u.id ? (pendingByUser.get(u.id) ?? 0) : 0,
                    status: hasExpiringHolidays(balances[idx]?.data?.periods)
                        ? 'needs-attention'
                        : 'on-track',
                };
            });

            setUsers(mapped);
        } catch (err) {
            showApiError(err, 'Failed to load team members');
        }
    };

    useEffect(() => {
        loadUsers();
    }, []);

    const handleAddUser = () => {
        setUserToEdit(null);
        setIsModalOpen(true);
    };

    const handleSaveUser = async ({
                                      firstName,
                                      lastName,
                                      email,
                                      password,
                                  }: {
        firstName: string;
        lastName: string;
        email: string;
        password?: string;
    }) => {
        if (!password || password.length < 8) {
            alert('Temporary password must be at least 8 characters long.');
            return;
        }
        try {
            // Send the SystemOwner-provided / generated temporary password instead of a hardcoded default
            await MyApi.api.userCreateUser({
                firstName,
                lastName,
                email,
                password,
                role: Role.Employee,
            });
            await loadUsers();
            setIsModalOpen(false);
        } catch (err) {
            showApiError(err, 'Failed to create employee.');
        }
    };

    const handleOpenProfile = (id: string) => {
        navigate(`/users/${id}`);
    };

    return (
        <div className="management-page-wrapper">
            <main className="management-container">
                {/* Header Row: Title & Subtitle + Member Stats Widget */}
                <div className="management-header-row">
                    <header className="management-header-titles">
                        <span className="management-eyebrow">ADMINISTRATION</span>
                        <h1 className="management-title">Team management</h1>
                        <p className="management-subtitle">
                            Select an employee to review their vacation activity and requests.
                        </p>
                    </header>

                    {/* Top-Right Pill Widget */}
                    <div className="team-count-widget">
                        <div className="widget-icon">👥</div>
                        <div className="widget-info">
                            <span className="widget-number">{users.length}</span>
                            <span className="widget-label">TEAM MEMBERS</span>
                        </div>
                        {isSystemOwner && (
                            <button
                                type="button"
                                className="widget-add-btn"
                                onClick={handleAddUser}
                                aria-label="Add employee"
                                title="Add Employee"
                            >
                                +
                            </button>
                        )}
                    </div>
                </div>

                {/* Legend Row */}
                <div className="management-legend-row">
                    <div className="legend-item">
                        <span className="legend-badge check-mark">✓</span>
                        <span>Vacation plan on track</span>
                    </div>
                    <div className="legend-item">
                        <span className="legend-badge alert-mark">!</span>
                        <span>Expiring days need to be planned</span>
                    </div>
                </div>

                {/* Employees Grid */}
                <section className="management-grid" aria-label="Team members list">
                    {users.map((user) => (
                        <UserCard
                            key={user.id}
                            user={user}
                            onOpenProfile={handleOpenProfile}
                        />
                    ))}
                </section>
            </main>

            {isSystemOwner && (
                <UserModal
                    isOpen={isModalOpen}
                    userToEdit={userToEdit}
                    onClose={() => setIsModalOpen(false)}
                    onSave={handleSaveUser}
                />
            )}
        </div>
    );
}