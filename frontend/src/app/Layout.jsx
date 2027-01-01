import { NavLink, Outlet } from 'react-router';

import { useAuth, useUser } from '../features/auth/AuthContext';
import { Avatar } from '../shared/components/Avatar';
import { Icon } from '../shared/components/Icon';

const links = {
  Customer: [
    { to: '/tickets', label: 'My tickets', icon: 'tickets' },
    { to: '/tickets/new', label: 'New ticket', icon: 'plus' },
  ],
  Agent: [
    { to: '/queue', label: 'Queue', icon: 'inbox' },
    { to: '/tickets', label: 'My tickets', icon: 'tickets' },
  ],
  Admin: [
    { to: '/tickets', label: 'All tickets', icon: 'tickets' },
    { to: '/sla', label: 'SLA overview', icon: 'clock' },
    { to: '/team', label: 'Team', icon: 'team' },
    { to: '/audit', label: 'Audit log', icon: 'log' },
  ],
};

export function Layout() {
  const user = useUser();
  const { signOut } = useAuth();
  return (
    <div className="shell">
      <a className="skip-link" href="#content">
        Skip to content
      </a>
      <header className="sidebar">
        <span className="brand">
          <Icon name="headset" />
          <span>Call Center</span>
        </span>
        <nav aria-label="Main">
          {links[user.role].map((link) => (
            <NavLink key={link.to} to={link.to} end>
              <Icon name={link.icon} />
              {link.label}
            </NavLink>
          ))}
        </nav>
        <div className="account">
          <Avatar name={user.fullName} />
          <span className="account-name" title={user.fullName}>
            {user.fullName}
            <small>{user.role}</small>
          </span>
          <button type="button" onClick={signOut}>
            <Icon name="signOut" />
            <span>Sign out</span>
          </button>
        </div>
      </header>
      <main className="content" id="content" tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  );
}
