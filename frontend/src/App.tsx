import { FormEvent, useEffect, useMemo, useState } from 'react'
import { api, getStoredAuth, saveAuth } from './api'
import type { AuthResponse, SubscriptionStatus, Task, TaskPriority, TaskRequest, TaskStatus } from './types'
import './styles.css'

const statusLabels: Record<TaskStatus, string> = { 0: 'To do', 1: 'In progress', 2: 'Completed', 3: 'Cancelled' }
const priorityLabels: Record<TaskPriority, string> = { 0: 'Low', 1: 'Medium', 2: 'High', 3: 'Critical' }

const emptyTask: TaskRequest = { title: '', description: '', status: 0, priority: 1, dueDate: null }

function toInputDate(value?: string | null) {
  return value ? value.slice(0, 16) : ''
}

function toTaskRequest(task: Task): TaskRequest {
  return { title: task.title, description: task.description ?? '', status: task.status, priority: task.priority, dueDate: toInputDate(task.dueDate) || null }
}

function App() {
  const [auth, setAuth] = useState<AuthResponse | null>(() => getStoredAuth())
  const [tasks, setTasks] = useState<Task[]>([])
  const [subscription, setSubscription] = useState<SubscriptionStatus | null>(null)
  const [taskForm, setTaskForm] = useState<TaskRequest>(emptyTask)
  const [editingId, setEditingId] = useState<number | null>(null)
  const [authMode, setAuthMode] = useState<'login' | 'register'>('login')
  const [authForm, setAuthForm] = useState({ name: '', email: '', password: '' })
  const [loading, setLoading] = useState(false)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  const [filter, setFilter] = useState<'all' | 'active' | 'completed'>('all')

  async function loadTasks() {
    setLoading(true)
    try { setTasks(await api.getTasks()); setError('') }
    catch (err) { setError(err instanceof Error ? err.message : 'Unable to load tasks.') }
    finally { setLoading(false) }
  }

  async function loadSubscription() {
    try { setSubscription(await api.getSubscription()) }
    catch (err) { setSubscription(null); setError(err instanceof Error ? err.message : 'Unable to load subscription.') }
  }

  useEffect(() => {
    if (auth) {
      void loadTasks()
      void loadSubscription()
    }
  }, [auth])

  const filteredTasks = useMemo(() => tasks.filter(task => filter === 'all' || filter === 'active' && task.status !== 2 || filter === 'completed' && task.status === 2), [tasks, filter])
  const completedCount = tasks.filter(task => task.status === 2).length

  async function submitAuth(event: FormEvent) {
    event.preventDefault(); setLoading(true); setError(''); setMessage('')
    try {
      const result = authMode === 'login'
        ? await api.login({ email: authForm.email, password: authForm.password })
        : await api.register(authForm)
      saveAuth(result); setAuth(result); setMessage(`Welcome, ${result.name}.`)
    } catch (err) { setError(err instanceof Error ? err.message : 'Authentication failed.') }
    finally { setLoading(false) }
  }

  async function submitTask(event: FormEvent) {
    event.preventDefault(); setLoading(true); setError(''); setMessage('')
    try {
      const data = { ...taskForm, dueDate: taskForm.dueDate || null }
      if (editingId === null) {
        const created = await api.createTask(data); setTasks(current => [created, ...current]); void loadSubscription(); setMessage('Task created.')
      } else {
        const updated = await api.updateTask(editingId, data); setTasks(current => current.map(task => task.id === updated.id ? updated : task)); setMessage('Task updated.')
      }
      setTaskForm(emptyTask); setEditingId(null)
    } catch (err) { setError(err instanceof Error ? err.message : 'Unable to save task.') }
    finally { setLoading(false) }
  }

  async function removeTask(id: number) {
    if (!window.confirm('Delete this task?')) return
    try { await api.deleteTask(id); setTasks(current => current.filter(task => task.id !== id)); setMessage('Task deleted.') }
    catch (err) { setError(err instanceof Error ? err.message : 'Unable to delete task.') }
    finally { void loadSubscription() }
  }

  function logout() { saveAuth(null); setAuth(null); setTasks([]); setSubscription(null); setMessage('') }

  if (!auth) return <main className="auth-shell"><section className="auth-card"><div className="brand-mark">TF</div><p className="eyebrow">TASK MANAGEMENT</p><h1>Get more done.<br /><span>Feel in control.</span></h1><p className="muted">Organize your work, track deadlines, and keep your day moving forward.</p><form onSubmit={submitAuth} className="stack-form">
    {authMode === 'register' && <label>Name<input required value={authForm.name} onChange={event => setAuthForm({ ...authForm, name: event.target.value })} placeholder="Your name" /></label>}
    <label>Email<input required type="email" value={authForm.email} onChange={event => setAuthForm({ ...authForm, email: event.target.value })} placeholder="you@example.com" /></label>
    <label>Password<input required minLength={8} type="password" value={authForm.password} onChange={event => setAuthForm({ ...authForm, password: event.target.value })} placeholder="At least 8 characters" /></label>
    {error && <p className="error">{error}</p>}<button className="primary wide" disabled={loading}>{loading ? 'Please wait…' : authMode === 'login' ? 'Sign in' : 'Create account'}</button>
  </form><p className="switch-auth">{authMode === 'login' ? 'New here?' : 'Already have an account?'} <button className="link-button" onClick={() => { setAuthMode(authMode === 'login' ? 'register' : 'login'); setError('') }}>{authMode === 'login' ? 'Create an account' : 'Sign in'}</button></p></section></main>

  const taskLimitPercent = subscription ? Math.min(100, Math.round(subscription.activeTaskCount / subscription.activeTaskLimit * 100)) : 0
  const mcpLimitPercent = subscription?.mcpMonthlyLimit ? Math.min(100, Math.round(subscription.mcpUsage / subscription.mcpMonthlyLimit * 100)) : 0

  return <main className="app-shell"><header className="topbar"><div className="brand"><div className="brand-mark small">TF</div><span>Task<span>Flow</span></span></div><div className="user-menu"><div className="avatar">{auth.name.slice(0, 1).toUpperCase()}</div><span>{auth.name}</span><button className="ghost" onClick={logout}>Log out</button></div></header><section className="content"><div className="intro"><div><p className="eyebrow">MY WORKSPACE</p><h1>Good day, {auth.name.split(' ')[0]}.</h1><p className="muted">Here’s what’s happening with your tasks today.</p></div><button className="primary" onClick={() => { setTaskForm(emptyTask); setEditingId(null); document.getElementById('task-form')?.scrollIntoView({ behavior: 'smooth' }) }}>+ New task</button></div>{(message || error) && <div className={error ? 'notice error-box' : 'notice'}>{error || message}</div>}<div className="stats"><div><span>Total tasks</span><strong>{tasks.length}</strong></div><div><span>Completed</span><strong>{completedCount}</strong></div><div><span>In progress</span><strong>{tasks.filter(task => task.status === 1).length}</strong></div><div><span>Completion rate</span><strong>{tasks.length ? Math.round(completedCount / tasks.length * 100) : 0}%</strong></div></div><section className="plan-panel"><div className="plan-copy"><div><p className="eyebrow">YOUR PLAN</p><div className="plan-title-row"><h2>{subscription?.planName ?? 'Loading plan…'}</h2><span className={subscription?.plan === 'Pro' ? 'plan-badge pro' : 'plan-badge'}>{subscription?.plan ?? '—'}</span></div><p className="muted">{subscription?.mcpEnabled ? 'MCP is available for your account.' : 'Upgrade to unlock MCP tools and more tasks.'}</p></div><button className="outline-button" disabled>{subscription?.plan === 'Pro' ? 'Pro plan active' : 'Upgrade to Pro — coming soon'}</button></div><div className="plan-metrics"><div className="plan-metric"><div className="metric-label"><span>Active tasks</span><strong>{subscription ? `${subscription.activeTaskCount} / ${subscription.activeTaskLimit}` : '—'}</strong></div><div className="progress-track"><div className="progress-fill" style={{ width: `${taskLimitPercent}%` }} /></div></div><div className="plan-metric"><div className="metric-label"><span>MCP this month</span><strong>{subscription?.mcpMonthlyLimit ? `${subscription.mcpUsage} / ${subscription.mcpMonthlyLimit}` : 'Not available'}</strong></div><div className="progress-track"><div className="progress-fill accent" style={{ width: `${mcpLimitPercent}%` }} /></div></div><div className="plan-status"><span className="status-pulse" />{subscription?.status ?? 'Loading'}{subscription?.endsAt && ` · renews ${new Date(subscription.endsAt).toLocaleDateString()}`}</div></div></section><div className="workspace"><section className="panel tasks-panel"><div className="panel-heading"><div><h2>Your tasks</h2><p className="muted">Keep your priorities clear.</p></div><div className="filters">{(['all', 'active', 'completed'] as const).map(value => <button key={value} className={filter === value ? 'filter active' : 'filter'} onClick={() => setFilter(value)}>{value}</button>)}</div></div>{loading && <p className="muted">Loading…</p>}{!loading && filteredTasks.length === 0 && <div className="empty"><span>✓</span><h3>No tasks here</h3><p>Create a task to get started.</p></div>}<div className="task-list">{filteredTasks.map(task => <article className="task-row" key={task.id}><div className={`status-dot status-${task.status}`} /><div className="task-main"><div className="task-title-line"><h3>{task.title}</h3><span className={`priority priority-${task.priority}`}>{priorityLabels[task.priority]}</span></div><p>{task.description || 'No description'}</p><div className="task-meta"><span>{statusLabels[task.status]}</span>{task.dueDate && <span>Due {new Date(task.dueDate).toLocaleDateString()}</span>}</div></div><div className="task-actions"><button className="icon-button" title="Edit" onClick={() => { setEditingId(task.id); setTaskForm(toTaskRequest(task)); document.getElementById('task-form')?.scrollIntoView({ behavior: 'smooth' }) }}>✎</button><button className="icon-button danger-text" title="Delete" onClick={() => void removeTask(task.id)}>×</button></div></article>)}</div></section><section className="panel form-panel" id="task-form"><div className="panel-heading"><div><h2>{editingId === null ? 'Create a task' : 'Edit task'}</h2><p className="muted">Add the details that matter.</p></div>{editingId !== null && <button className="link-button" onClick={() => { setEditingId(null); setTaskForm(emptyTask) }}>Cancel</button>}</div><form onSubmit={submitTask} className="stack-form"><label>Title<input required maxLength={200} value={taskForm.title} onChange={event => setTaskForm({ ...taskForm, title: event.target.value })} placeholder="What needs to be done?" /></label><label>Description<textarea maxLength={1000} rows={4} value={taskForm.description} onChange={event => setTaskForm({ ...taskForm, description: event.target.value })} placeholder="Add some context…" /></label><div className="form-grid"><label>Status<select value={taskForm.status} onChange={event => setTaskForm({ ...taskForm, status: Number(event.target.value) as TaskStatus })}>{Object.entries(statusLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label><label>Priority<select value={taskForm.priority} onChange={event => setTaskForm({ ...taskForm, priority: Number(event.target.value) as TaskPriority })}>{Object.entries(priorityLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label></div><label>Due date<input type="datetime-local" value={taskForm.dueDate ?? ''} onChange={event => setTaskForm({ ...taskForm, dueDate: event.target.value || null })} /></label><button className="primary wide" disabled={loading}>{editingId === null ? 'Create task' : 'Save changes'}</button></form></section></div></section></main>
}

export default App
