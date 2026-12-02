import type { FormEvent } from 'react'
import type { TaskPriority, TaskRequest, TaskStatus } from '../types'
import { Icon, priorityLabels, statusLabels } from './ui'

export function TaskDrawer({
  open,
  editing,
  form,
  saving,
  onChange,
  onSubmit,
  onClose
}: {
  open: boolean
  editing: boolean
  form: TaskRequest
  saving: boolean
  onChange: (form: TaskRequest) => void
  onSubmit: (event: FormEvent) => void
  onClose: () => void
}) {
  if (!open) return null

  const title = editing ? 'Edit task' : 'Create task'

  return (
    <div className="drawer-root">
      <div className="drawer-backdrop" onClick={onClose} aria-hidden="true" />
      <aside className="drawer" role="dialog" aria-modal="true" aria-labelledby="drawer-title">
        <header className="drawer-head">
          <div>
            <p className="eyebrow">{editing ? 'Update work item' : 'New work item'}</p>
            <h2 id="drawer-title">{title}</h2>
          </div>
          <button className="icon-btn" onClick={onClose} aria-label="Close panel">
            <Icon name="close" size={18} />
          </button>
        </header>

        <form className="drawer-form" onSubmit={onSubmit}>
          <label>
            Title
            <input
              required
              maxLength={200}
              autoFocus
              value={form.title}
              onChange={event => onChange({ ...form, title: event.target.value })}
              placeholder="What needs to be done?"
            />
          </label>

          <label>
            Description
            <textarea
              rows={5}
              maxLength={1000}
              value={form.description}
              onChange={event => onChange({ ...form, description: event.target.value })}
              placeholder="Add context, acceptance criteria or links…"
            />
          </label>

          <div className="form-row">
            <label>
              Status
              <select
                value={form.status}
                onChange={event => onChange({ ...form, status: Number(event.target.value) as TaskStatus })}
              >
                {Object.entries(statusLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </label>

            <label>
              Priority
              <select
                value={form.priority}
                onChange={event => onChange({ ...form, priority: Number(event.target.value) as TaskPriority })}
              >
                {Object.entries(priorityLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <label>
            Due date
            <input
              type="datetime-local"
              value={form.dueDate ?? ''}
              onChange={event => onChange({ ...form, dueDate: event.target.value || null })}
            />
          </label>

          <footer className="drawer-actions">
            <button type="button" className="btn btn-ghost" onClick={onClose}>
              Cancel
            </button>
            <button className="btn btn-primary" disabled={saving}>
              {saving ? 'Saving…' : editing ? 'Save changes' : 'Create task'}
            </button>
          </footer>
        </form>
      </aside>
    </div>
  )
}
