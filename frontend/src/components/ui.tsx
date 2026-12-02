import type { ReactNode } from 'react'
import type { SubscriptionStatus, TaskPriority, TaskStatus } from '../types'

export const statusLabels: Record<TaskStatus, string> = {
  0: 'To do',
  1: 'In progress',
  2: 'Completed',
  3: 'Cancelled'
}

export const priorityLabels: Record<TaskPriority, string> = {
  0: 'Low',
  1: 'Medium',
  2: 'High',
  3: 'Critical'
}

export type IconName =
  | 'grid'
  | 'tasks'
  | 'billing'
  | 'shield'
  | 'plus'
  | 'close'
  | 'edit'
  | 'trash'
  | 'logout'
  | 'menu'
  | 'refresh'
  | 'check'
  | 'clock'
  | 'alert'
  | 'arrow'
  | 'lock'
  | 'activity'
  | 'chevron'

const iconPaths: Record<IconName, string> = {
  grid: 'M4 4h6v6H4zM14 4h6v6h-6zM14 14h6v6h-6zM4 14h6v6H4z',
  tasks: 'M9 11l3 3L22 4M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11',
  billing: 'M2 5h20v14H2zM2 10h20',
  shield: 'M12 2l8 4v6c0 5-3.5 8-8 10-4.5-2-8-5-8-10V6z',
  plus: 'M12 5v14M5 12h14',
  close: 'M18 6L6 18M6 6l12 12',
  edit: 'M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z',
  trash: 'M3 6h18M8 6V4h8v2M19 6l-1 14H6L5 6M10 11v6M14 11v6',
  logout: 'M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9',
  menu: 'M3 6h18M3 12h18M3 18h18',
  refresh: 'M21 12a9 9 0 1 1-3-6.7M21 3v6h-6',
  check: 'M20 6L9 17l-5-5',
  clock: 'M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20zM12 6v6l4 2',
  alert: 'M12 9v4M12 17h.01M10.3 3.9L2 18a2 2 0 0 0 1.7 3h16.6a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z',
  arrow: 'M5 12h14M13 6l6 6-6 6',
  lock: 'M5 11h14v10H5zM8 11V7a4 4 0 0 1 8 0v4',
  activity: 'M22 12h-4l-3 9L9 3l-3 9H2',
  chevron: 'M15 18l-6-6 6-6'
}

export function Icon({ name, size = 18 }: { name: IconName; size?: number }) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.7}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      <path d={iconPaths[name]} />
    </svg>
  )
}

export function StatusBadge({ status }: { status: TaskStatus }) {
  return <span className={`badge status-${status}`}>{statusLabels[status]}</span>
}

export function PriorityBadge({ priority }: { priority: TaskPriority }) {
  return <span className={`badge priority-${priority}`}>{priorityLabels[priority]}</span>
}

export function Progress({ value, tone = 'primary' }: { value: number; tone?: 'primary' | 'accent' | 'success' }) {
  const percent = Math.min(100, Math.max(0, Math.round(value)))
  return (
    <div
      className="progress"
      role="progressbar"
      aria-valuenow={percent}
      aria-valuemin={0}
      aria-valuemax={100}
    >
      <div className={`progress-bar ${tone}`} style={{ width: `${percent}%` }} />
    </div>
  )
}

export function Kpi({
  label,
  value,
  note,
  icon,
  tone = 'primary'
}: {
  label: string
  value: string | number
  note?: string
  icon: IconName
  tone?: 'primary' | 'success' | 'warning' | 'neutral'
}) {
  return (
    <article className="kpi">
      <span className={`kpi-icon ${tone}`}>
        <Icon name={icon} />
      </span>
      <div className="kpi-body">
        <span className="kpi-label">{label}</span>
        <strong className="kpi-value">{value}</strong>
        {note && <span className="kpi-note">{note}</span>}
      </div>
    </article>
  )
}

export function EmptyState({ title, description, action }: { title: string; description: string; action?: ReactNode }) {
  return (
    <div className="empty">
      <span className="empty-icon">
        <Icon name="check" size={20} />
      </span>
      <h3>{title}</h3>
      <p>{description}</p>
      {action}
    </div>
  )
}

export type ToastMessage = { id: number; tone: 'success' | 'error'; text: string }

export function Toasts({ toast, onDismiss }: { toast: ToastMessage | null; onDismiss: () => void }) {
  if (!toast) return null
  return (
    <div className="toast-region" role="status" aria-live="polite">
      <div className={`toast ${toast.tone}`}>
        <span className="toast-icon">
          <Icon name={toast.tone === 'success' ? 'check' : 'alert'} size={16} />
        </span>
        <p>{toast.text}</p>
        <button className="toast-close" onClick={onDismiss} aria-label="Dismiss notification">
          <Icon name="close" size={14} />
        </button>
      </div>
    </div>
  )
}

export function PlanCard({
  subscription,
  onUpgrade,
  upgrading,
  detailed = false
}: {
  subscription: SubscriptionStatus | null
  onUpgrade: () => void
  upgrading: boolean
  detailed?: boolean
}) {
  const isPro = subscription?.plan === 'Pro'
  const taskPercent = subscription?.activeTaskLimit
    ? (subscription.activeTaskCount / subscription.activeTaskLimit) * 100
    : 0
  const mcpPercent = subscription?.mcpMonthlyLimit
    ? (subscription.mcpUsage / subscription.mcpMonthlyLimit) * 100
    : 0
  const price = subscription ? (subscription.priceMinor / 100).toLocaleString() : null

  return (
    <section className={`plan-card ${isPro ? 'pro' : ''}`}>
      <header className="plan-head">
        <div>
          <p className="eyebrow">Current plan</p>
          <div className="plan-name-row">
            <h2>{subscription?.planName ?? 'Loading…'}</h2>
            <span className="plan-chip">{subscription?.plan ?? '—'}</span>
          </div>
        </div>
        <span className={`plan-state ${isPro ? 'ok' : ''}`}>
          <i />
          {subscription?.status ?? 'Loading'}
        </span>
      </header>

      <p className="plan-price">
        {isPro ? `${price} ${subscription?.currency} / month` : 'Free · no card required'}
      </p>
      <p className="plan-copy">
        {subscription?.mcpEnabled
          ? 'MCP tools are enabled and your allowances are active.'
          : 'Upgrade to unlock MCP tooling and a much higher active-task ceiling.'}
      </p>

      <div className="plan-meters">
        <div className="meter">
          <div className="meter-head">
            <span>Active tasks</span>
            <strong>{subscription ? `${subscription.activeTaskCount} / ${subscription.activeTaskLimit}` : '—'}</strong>
          </div>
          <Progress value={taskPercent} />
        </div>
        <div className="meter">
          <div className="meter-head">
            <span>MCP operations this month</span>
            <strong>{subscription?.mcpMonthlyLimit ? `${subscription.mcpUsage} / ${subscription.mcpMonthlyLimit}` : 'Not included'}</strong>
          </div>
          <Progress value={mcpPercent} tone="accent" />
        </div>
      </div>

      {detailed && (
        <ul className="plan-features">
          <li>
            <Icon name="check" size={15} />
            Up to {subscription?.activeTaskLimit ?? 20} active tasks on your plan
          </li>
          <li>
            <Icon name="check" size={15} />
            {subscription?.mcpEnabled ? 'MCP tools enabled' : 'MCP tools are a Pro feature'}
          </li>
          <li>
            <Icon name="check" size={15} />
            {subscription?.mcpMonthlyLimit
              ? `${subscription.mcpMonthlyLimit.toLocaleString()} MCP operations every month`
              : 'A monthly MCP quota arrives with Pro'}
          </li>
        </ul>
      )}

      <div className="plan-actions">
        {isPro ? (
          <span className="plan-renew">
            Renews {subscription?.endsAt ? new Date(subscription.endsAt).toLocaleDateString() : '—'}
          </span>
        ) : (
          <button
            className="btn btn-accent"
            onClick={onUpgrade}
            disabled={upgrading || !subscription?.upgradePriceMinor}
          >
            {upgrading
              ? 'Opening checkout…'
              : subscription?.upgradePriceMinor
                ? `Upgrade to Pro — ${(subscription.upgradePriceMinor / 100).toLocaleString()} ${subscription.currency}`
                : 'Upgrade unavailable'}
            {!upgrading && subscription?.upgradePriceMinor ? <Icon name="arrow" size={16} /> : null}
          </button>
        )}
      </div>
      {!isPro && <p className="plan-fine">Secure checkout · cancel anytime</p>}
    </section>
  )
}
