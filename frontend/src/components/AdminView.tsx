import { useState } from 'react'
import { api } from '../api'
import type { AdminPayment } from '../types'
import { EmptyState, Icon } from './ui'

function money(amountMinor: number, currency: string) {
  return `${(amountMinor / 100).toLocaleString(undefined, { minimumFractionDigits: 2 })} ${currency}`
}

export function AdminView({
  payments,
  loading,
  onRefresh,
  onRefunded
}: {
  payments: AdminPayment[] | null
  loading: boolean
  onRefresh: () => void
  onRefunded: () => void
}) {
  const [target, setTarget] = useState<AdminPayment | null>(null)
  const [reason, setReason] = useState('')
  const [refunding, setRefunding] = useState(false)
  const [error, setError] = useState('')

  const paid = payments?.filter(payment => payment.status === 'Paid') ?? []
  const collected = paid.reduce((total, payment) => total + payment.amountMinor, 0)
  const currency = payments?.[0]?.currency ?? 'EGP'

  async function confirmRefund() {
    if (!target) return
    setRefunding(true)
    setError('')
    try {
      await api.refundPayment(target.paymentId, reason.trim() || undefined)
      setTarget(null)
      setReason('')
      onRefunded()
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to refund the payment.')
    } finally {
      setRefunding(false)
    }
  }

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi compact">
          <div className="kpi-body">
            <span className="kpi-label">Payments</span>
            <strong className="kpi-value">{payments?.length ?? '—'}</strong>
            <span className="kpi-note">All attempts across accounts</span>
          </div>
        </div>
        <div className="kpi compact">
          <div className="kpi-body">
            <span className="kpi-label">Paid</span>
            <strong className="kpi-value">{payments ? paid.length : '—'}</strong>
            <span className="kpi-note">Completed transactions</span>
          </div>
        </div>
        <div className="kpi compact">
          <div className="kpi-body">
            <span className="kpi-label">Collected</span>
            <strong className="kpi-value">{payments ? money(collected, currency) : '—'}</strong>
            <span className="kpi-note">Excluding refunds</span>
          </div>
        </div>
      </div>

      <section className="card">
        <header className="card-head">
          <div>
            <h3>Payments</h3>
            <p>A refund also cancels the linked subscription.</p>
          </div>
          <button className="btn btn-ghost" onClick={onRefresh} disabled={loading}>
            <Icon name="refresh" size={15} />
            {loading ? 'Refreshing…' : 'Refresh'}
          </button>
        </header>

        {payments === null || loading ? (
          <div className="table-loading">
            <span className="spinner" />
            Loading payments…
          </div>
        ) : payments.length === 0 ? (
          <EmptyState title="No payments yet" description="New checkouts will appear here as soon as they are created." />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th scope="col">#</th>
                  <th scope="col">Customer</th>
                  <th scope="col">Plan</th>
                  <th scope="col">Amount</th>
                  <th scope="col">Status</th>
                  <th scope="col">Created</th>
                  <th scope="col">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {payments.map(payment => (
                  <tr key={payment.paymentId}>
                    <td className="cell-id">{payment.paymentId}</td>
                    <td>
                      <div className="cell-task">
                        <div>
                          <strong>{payment.userName}</strong>
                          <span className="cell-sub">{payment.userEmail}</span>
                        </div>
                      </div>
                    </td>
                    <td>{payment.plan}</td>
                    <td className="cell-amount">{money(payment.amountMinor, payment.currency)}</td>
                    <td>
                      <span className={`badge pay-${payment.status.toLowerCase()}`}>{payment.status}</span>
                    </td>
                    <td className="cell-due">{new Date(payment.createdAt).toLocaleDateString()}</td>
                    <td className="cell-actions">
                      {payment.status === 'Paid' ? (
                        <button
                          className="btn btn-ghost btn-sm"
                          onClick={() => {
                            setTarget(payment)
                            setReason('')
                            setError('')
                          }}
                        >
                          Refund
                        </button>
                      ) : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {target && (
        <div className="dialog-root">
          <div className="drawer-backdrop" onClick={() => (refunding ? null : setTarget(null))} aria-hidden="true" />
          <div className="dialog" role="dialog" aria-modal="true" aria-labelledby="refund-title">
            <header className="dialog-head">
              <div>
                <p className="eyebrow">Refund payment</p>
                <h2 id="refund-title">
                  #{target.paymentId} · {money(target.amountMinor, target.currency)}
                </h2>
              </div>
              <button className="icon-btn" onClick={() => setTarget(null)} aria-label="Close dialog" disabled={refunding}>
                <Icon name="close" size={18} />
              </button>
            </header>
            <p className="dialog-copy">
              {target.userName} ({target.userEmail}) will be refunded, and the linked subscription will be cancelled
              immediately. This cannot be undone.
            </p>
            <label>
              Reason <span className="optional">optional</span>
              <input
                value={reason}
                maxLength={500}
                placeholder="e.g. Customer request"
                onChange={event => setReason(event.target.value)}
              />
            </label>
            {error && <p className="form-error">{error}</p>}
            <div className="dialog-actions">
              <button className="btn btn-ghost" onClick={() => setTarget(null)} disabled={refunding}>
                Cancel
              </button>
              <button className="btn btn-danger" onClick={() => void confirmRefund()} disabled={refunding}>
                {refunding ? 'Refunding…' : 'Confirm refund'}
              </button>
            </div>
          </div>
        </div>
      )}
    </>
  )
}
