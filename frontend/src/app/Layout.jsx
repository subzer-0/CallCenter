import { NavLink, Outlet } from 'react-router';

import { useAuth, useUser } from '../features/auth/AuthContext';

const links = {
  Customer: [
    { to: '/tickets', label: 'My tickets' },
    { to: '/tickets/new', label: 'New ticket' },
  ],
  Agent: [
    { to: '/queue', label: 'Queue' },
    { to: '/tickets', label: 'My tickets' },
  ],
  Admin: [
    { to: '/tickets', label: 'All tickets' },
    { to: '/sla', label: 'SLA overview' },
    { to: '/audit', label: 'Audit log' },
  ],
};

export function Layout() {
  const user = useUser();
  const { signOut } = useAuth();
  return (
    <div className="shell">
      <header className="sidebar">
        <span className="brand">Call Center</span>
        <nav aria-label="Main">
          {links[user.role].map((link) => (
            <NavLink key={link.to} to={link.to} end>
              {link.label}
            </NavLink>
          ))}
        </nav>
        <div className="account">
          <span>
            {user.fullName}
            <small>{user.role}</small>
          </span>
          <button type="button" onClick={signOut}>
            Sign out
          </button>
        </div>
      </header>
      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}
