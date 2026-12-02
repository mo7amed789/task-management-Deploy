import type { AuthResponse, SubscriptionStatus } from '../types'
import { Icon, PlanCard } from './ui'

export function BillingView({
  subscription,
  user,
  onUpgrade,
  upgrading
}: {
  subscription: SubscriptionStatus | null
  user: AuthResponse
  onUpgrade: () => void
  upgrading: boolean
}) {
  return (
    <div className="billing-grid">
      <PlanCard subscription={subscription} onUpgrade={onUpgrade} upgrading={upgrading} detailed />

      <section className="card side-card">
        <header className="card-head">
          <div>
            <h3>Billing details</h3>
            <p>Account and subscription on record</p>
          </div>
        </header>

        <dl className="detail-list">
          <div>
            <dt>Account</dt>
            <dd>{user.name}</dd>
          </div>
          <div>
            <dt>Email</dt>
            <dd>{user.email}</dd>
          </div>
          <div>
            <dt>Plan</dt>
            <dd>{subscription?.planName ?? '—'}</dd>
          </div>
          <div>
            <dt>Status</dt>
            <dd>{subscription?.status ?? '—'}</dd>
          </div>
          <div>
            <dt>Renews</dt>
            <dd>{subscription?.endsAt ? new Date(subscription.endsAt).toLocaleDateString() : '—'}</dd>
          </div>
          <div>
            <dt>Currency</dt>
            <dd>{subscription?.currency ?? '—'}</dd>
          </div>
        </dl>

        <p className="side-note">
          <Icon name="lock" size={14} />
          Payments are processed securely through Paymob.
        </p>
      </section>
    </div>
  )
}
