import type { AuthResponse } from '../types'
import logoMark from '../assets/logo-mark.webp'
import { Icon, type IconName } from './ui'

export type View = 'overview' | 'tasks' | 'billing' | 'admin'

const navigation: { id: View; label: string; icon: IconName; adminOnly?: boolean }[] = [
  { id: 'overview', label: 'Overview', icon: 'grid' },
  { id: 'tasks', label: 'Tasks', icon: 'tasks' },
  { id: 'billing', label: 'Plan & billing', icon: 'billing' },
  { id: 'admin', label: 'Payments', icon: 'shield', adminOnly: true }
]

function initials(name: string) {
  return name
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map(part => part[0]?.toUpperCase() ?? '')
    .join('')
}

export function Sidebar({
  view,
  onNavigate,
  user,
  onLogout,
  open,
  onClose,
  collapsed,
  onToggle
}: {
  view: View
  onNavigate: (view: View) => void
  user: AuthResponse
  onLogout: () => void
  open: boolean
  onClose: () => void
  collapsed: boolean
  onToggle: () => void
}) {
  return (
    <aside className={open ? 'sidebar open' : 'sidebar'}>
      <div className="sidebar-brand">
        <span className="brand-tile">
          <img src={logoMark} alt="" width={26} height={25} />
        </span>
        <div>
          <strong>TaskFlow</strong>
          <span>Workspace</span>
        </div>
        <button
          className="icon-btn sidebar-toggle"
          onClick={onToggle}
          aria-label={collapsed ? 'Expand navigation' : 'Collapse navigation'}
          aria-expanded={!collapsed}
          title={collapsed ? 'Expand navigation' : 'Collapse navigation'}
        >
          <Icon name="chevron" size={16} />
        </button>
      </div>

      <nav className="sidebar-nav" aria-label="Workspace">
        <p className="nav-label">Workspace</p>
        {navigation
          .filter(item => !item.adminOnly || user.role === 'Admin')
          .map(item => (
            <button
              key={item.id}
              className={view === item.id ? 'nav-item active' : 'nav-item'}
              onClick={() => {
                onNavigate(item.id)
                onClose()
              }}
              aria-current={view === item.id ? 'page' : undefined}
            >
              <Icon name={item.icon} size={17} />
              <span>{item.label}</span>
            </button>
          ))}
      </nav>

      <div className="sidebar-footer">
        <div className="user-card">
          <span className="avatar">{initials(user.name)}</span>
          <div className="user-copy">
            <strong>{user.name}</strong>
            <span>{user.email}</span>
          </div>
        </div>
        <button className="btn btn-dark-ghost" onClick={onLogout} aria-label="Sign out" title="Sign out">
          <Icon name="logout" size={16} />
          <span>Sign out</span>
        </button>
      </div>
    </aside>
  )
}
