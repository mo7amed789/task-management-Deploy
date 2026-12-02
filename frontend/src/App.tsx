import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { api, getStoredAuth, saveAuth, setSessionExpiredHandler } from './api'
import type { AdminPayment, AuthResponse, SubscriptionStatus, Task, TaskRequest } from './types'
import { AuthScreen } from './components/AuthScreen'
import type { AuthForm, AuthMode } from './components/AuthScreen'
import { Sidebar } from './components/Sidebar'
import type { View } from './components/Sidebar'
import { TaskDrawer } from './components/TaskDrawer'
import { TasksView } from './components/TasksView'
import type { TaskFilter } from './components/TasksView'
import { OverviewView } from './components/OverviewView'
import { BillingView } from './components/BillingView'
import { AdminView } from './components/AdminView'
import { Icon, Toasts } from './components/ui'
import type { ToastMessage } from './components/ui'
import './styles.css'

const emptyTask: TaskRequest = { title: '', description: '', status: 0, priority: 1, dueDate: null }

const viewTitles: Record<View, string> = {
  overview: 'Overview',
  tasks: 'Tasks',
  billing: 'Plan & billing',
  admin: 'Payments'
}

function toTaskRequest(task: Task): TaskRequest {
  return {
    title: task.title,
    description: task.description ?? '',
    status: task.status,
    priority: task.priority,
    dueDate: task.dueDate ? task.dueDate.slice(0, 16) : null
  }
}

function errorText(err: unknown, fallback: string) {
  return err instanceof Error ? err.message : fallback
}

function App() {
  const [auth, setAuth] = useState<AuthResponse | null>(() => getStoredAuth())
  const [view, setView] = useState<View>('overview')
  const [navOpen, setNavOpen] = useState(false)
  const [navCollapsed, setNavCollapsed] = useState(
    () => window.localStorage.getItem('taskflow.navCollapsed') === '1'
  )

  const [tasks, setTasks] = useState<Task[]>([])
  const [tasksLoading, setTasksLoading] = useState(false)
  const [filter, setFilter] = useState<TaskFilter>('all')

  const [drawerOpen, setDrawerOpen] = useState(false)
  const [editingId, setEditingId] = useState<number | null>(null)
  const [taskForm, setTaskForm] = useState<TaskRequest>(emptyTask)
  const [savingTask, setSavingTask] = useState(false)

  const [subscription, setSubscription] = useState<SubscriptionStatus | null>(null)
  const [checkoutLoading, setCheckoutLoading] = useState(false)
  const [adminPayments, setAdminPayments] = useState<AdminPayment[] | null>(null)
  const [paymentsLoading, setPaymentsLoading] = useState(false)

  const [toast, setToast] = useState<ToastMessage | null>(null)

  const [authMode, setAuthMode] = useState<AuthMode>('login')
  const [authForm, setAuthForm] = useState<AuthForm>({ name: '', email: '', password: '' })
  const [authLoading, setAuthLoading] = useState(false)
  const [authError, setAuthError] = useState('')

  function notify(text: string, tone: 'success' | 'error' = 'success') {
    setToast({ id: Date.now(), tone, text })
  }

  useEffect(() => {
    if (!toast) return
    const timer = window.setTimeout(() => setToast(null), 5000)
    return () => window.clearTimeout(timer)
  }, [toast])

  useEffect(() => {
    setSessionExpiredHandler(() => {
      setAuth(null)
      setTasks([])
      setSubscription(null)
      setAdminPayments(null)
      setToast(null)
    })
    return () => setSessionExpiredHandler(null)
  }, [])

  async function loadTasks() {
    setTasksLoading(true)
    try {
      setTasks(await api.getTasks())
    } catch (err) {
      notify(errorText(err, 'Unable to load tasks.'), 'error')
    } finally {
      setTasksLoading(false)
    }
  }

  async function loadSubscription() {
    try {
      setSubscription(await api.getSubscription())
    } catch (err) {
      setSubscription(null)
      notify(errorText(err, 'Unable to load subscription.'), 'error')
    }
  }

  async function loadPayments() {
    if (auth?.role !== 'Admin') return
    setPaymentsLoading(true)
    try {
      setAdminPayments(await api.getPayments())
    } catch (err) {
      setAdminPayments([])
      notify(errorText(err, 'Unable to load payments.'), 'error')
    } finally {
      setPaymentsLoading(false)
    }
  }

  useEffect(() => {
    if (!auth) return
    void loadTasks()
    void loadSubscription()
    void loadPayments()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [auth])

  useEffect(() => {
    if (!auth) return
    const params = new URLSearchParams(window.location.search)
    const paymentId = Number(params.get('payment'))
    if (!Number.isInteger(paymentId) || paymentId <= 0) return

    let cancelled = false
    let attempts = 0

    async function pollPayment() {
      try {
        const payment = await api.getPayment(paymentId)
        if (cancelled) return
        if (payment.status === 'Paid') {
          notify('Payment received. Your Pro plan is now active.')
          window.history.replaceState({}, '', window.location.pathname)
          void loadSubscription()
        } else if (payment.status === 'Failed' || payment.status === 'Cancelled') {
          notify('The payment was not completed. You can try again.', 'error')
          window.history.replaceState({}, '', window.location.pathname)
        } else if (attempts++ < 10) {
          window.setTimeout(() => void pollPayment(), 3000)
        } else {
          notify('Payment is still being confirmed. Refresh in a moment.', 'error')
        }
      } catch (err) {
        if (!cancelled) notify(errorText(err, 'Unable to read the payment status.'), 'error')
      }
    }

    void pollPayment()
    return () => {
      cancelled = true
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [auth])

  async function submitAuth(event: FormEvent) {
    event.preventDefault()
    setAuthLoading(true)
    setAuthError('')
    try {
      const result =
        authMode === 'login'
          ? await api.login({ email: authForm.email, password: authForm.password })
          : await api.register(authForm)
      saveAuth(result)
      setAuth(result)
      setAuthForm({ name: '', email: '', password: '' })
      setView('overview')
    } catch (err) {
      setAuthError(errorText(err, 'Authentication failed.'))
    } finally {
      setAuthLoading(false)
    }
  }

  function openCreate() {
    setEditingId(null)
    setTaskForm(emptyTask)
    setDrawerOpen(true)
  }

  function openEdit(task: Task) {
    setEditingId(task.id)
    setTaskForm(toTaskRequest(task))
    setDrawerOpen(true)
  }

  function closeDrawer() {
    if (savingTask) return
    setDrawerOpen(false)
    setEditingId(null)
    setTaskForm(emptyTask)
  }

  async function submitTask(event: FormEvent) {
    event.preventDefault()
    const data = { ...taskForm, dueDate: taskForm.dueDate || null }
    setSavingTask(true)
    try {
      if (editingId === null) {
        const created = await api.createTask(data)
        setTasks(current => [created, ...current])
        notify('Task created.')
      } else {
        const updated = await api.updateTask(editingId, data)
        setTasks(current => current.map(task => (task.id === updated.id ? updated : task)))
        notify('Task updated.')
      }
      setDrawerOpen(false)
      setEditingId(null)
      setTaskForm(emptyTask)
      void loadSubscription()
    } catch (err) {
      notify(errorText(err, 'Unable to save task.'), 'error')
    } finally {
      setSavingTask(false)
    }
  }

  async function removeTask(id: number) {
    if (!window.confirm('Delete this task? This cannot be undone.')) return
    try {
      await api.deleteTask(id)
      setTasks(current => current.filter(task => task.id !== id))
      notify('Task deleted.')
    } catch (err) {
      notify(errorText(err, 'Unable to delete task.'), 'error')
    } finally {
      void loadSubscription()
    }
  }

  async function startCheckout() {
    if (!subscription?.upgradePriceMinor || checkoutLoading) return
    setCheckoutLoading(true)
    try {
      const idempotencyKey =
        typeof crypto.randomUUID === 'function'
          ? crypto.randomUUID()
          : `${Date.now()}-${Math.random().toString(16).slice(2)}`
      const payment = await api.createPayment('Pro', idempotencyKey)
      if (payment.checkoutUrl) {
        window.location.assign(payment.checkoutUrl)
      } else {
        notify('This payment has already been completed.')
        void loadSubscription()
      }
    } catch (err) {
      notify(errorText(err, 'Unable to start checkout.'), 'error')
      setCheckoutLoading(false)
    }
  }

  function logout() {
    saveAuth(null)
    setAuth(null)
    setTasks([])
    setSubscription(null)
    setAdminPayments(null)
    setToast(null)
    setView('overview')
  }

  if (!auth) {
    return (
      <AuthScreen
        mode={authMode}
        form={authForm}
        onChange={setAuthForm}
        onSubmit={submitAuth}
        onSwitchMode={() => {
          setAuthMode(authMode === 'login' ? 'register' : 'login')
          setAuthError('')
        }}
        loading={authLoading}
        error={authError}
      />
    )
  }

  const firstName = auth.name.split(' ')[0]

  function toggleNav() {
    const next = !navCollapsed
    setNavCollapsed(next)
    window.localStorage.setItem('taskflow.navCollapsed', next ? '1' : '0')
  }

  return (
    <div className={navCollapsed ? 'app nav-collapsed' : 'app'}>
      <Sidebar
        view={view}
        onNavigate={setView}
        user={auth}
        onLogout={logout}
        open={navOpen}
        onClose={() => setNavOpen(false)}
        collapsed={navCollapsed}
        onToggle={toggleNav}
      />

      {navOpen && (
        <button className="nav-backdrop" aria-label="Close navigation" onClick={() => setNavOpen(false)} />
      )}

      <div className="main">
        <header className="topbar">
          <div className="topbar-left">
            <button className="icon-btn nav-toggle" onClick={() => setNavOpen(true)} aria-label="Open navigation">
              <Icon name="menu" size={19} />
            </button>
            <div className="topbar-title">
              <span>Workspace</span>
              <h1>{viewTitles[view]}</h1>
            </div>
          </div>

          <div className="topbar-actions">
            <span className="plan-pill hide-mobile">{subscription?.plan ?? '—'} plan</span>
            {(view === 'overview' || view === 'tasks') && (
              <button className="btn btn-primary" onClick={openCreate}>
                <Icon name="plus" size={16} />
                New task
              </button>
            )}
          </div>
        </header>

        <main className="page">
          {view === 'overview' && (
            <>
              <div className="page-head">
                <div>
                  <p className="eyebrow">Dashboard</p>
                  <h2>Good day, {firstName}.</h2>
                  <p className="muted">Here is where your work stands right now.</p>
                </div>
              </div>
              <OverviewView
                tasks={tasks}
                subscription={subscription}
                loading={tasksLoading}
                onNavigate={setView}
                onNew={openCreate}
                onEdit={openEdit}
                onDelete={id => void removeTask(id)}
                onUpgrade={() => void startCheckout()}
                upgrading={checkoutLoading}
              />
            </>
          )}

          {view === 'tasks' && (
            <>
              <div className="page-head">
                <div>
                  <p className="eyebrow">Work items</p>
                  <h2>Tasks</h2>
                  <p className="muted">Plan, prioritize and track every item in one place.</p>
                </div>
              </div>
              <TasksView
                tasks={tasks}
                filter={filter}
                onFilter={setFilter}
                loading={tasksLoading}
                onEdit={openEdit}
                onDelete={id => void removeTask(id)}
                onNew={openCreate}
              />
            </>
          )}

          {view === 'billing' && (
            <>
              <div className="page-head">
                <div>
                  <p className="eyebrow">Subscription</p>
                  <h2>Plan &amp; billing</h2>
                  <p className="muted">Review your plan, usage and upgrade options.</p>
                </div>
              </div>
              <BillingView
                subscription={subscription}
                user={auth}
                onUpgrade={() => void startCheckout()}
                upgrading={checkoutLoading}
              />
            </>
          )}

          {view === 'admin' && auth.role === 'Admin' && (
            <>
              <div className="page-head">
                <div>
                  <p className="eyebrow">Administration</p>
                  <h2>Payments</h2>
                  <p className="muted">Monitor transactions and process refunds.</p>
                </div>
              </div>
              <AdminView
                payments={adminPayments}
                loading={paymentsLoading}
                onRefresh={() => void loadPayments()}
                onRefunded={() => {
                  notify('Payment refunded and subscription cancelled.')
                  void loadPayments()
                  void loadSubscription()
                }}
              />
            </>
          )}
        </main>
      </div>

      <TaskDrawer
        open={drawerOpen}
        editing={editingId !== null}
        form={taskForm}
        saving={savingTask}
        onChange={setTaskForm}
        onSubmit={submitTask}
        onClose={closeDrawer}
      />

      <Toasts toast={toast} onDismiss={() => setToast(null)} />
    </div>
  )
}

export default App
