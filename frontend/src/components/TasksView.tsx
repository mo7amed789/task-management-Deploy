import { useMemo } from 'react'
import type { Task } from '../types'
import { EmptyState, Icon, PriorityBadge, StatusBadge } from './ui'

function formatDue(value?: string | null) {
  if (!value) return null
  return new Date(value).toLocaleDateString(undefined, { month: 'short', day: 'numeric' })
}

function isOverdue(task: Task) {
  return Boolean(task.dueDate) && task.status !== 2 && task.status !== 3 && new Date(task.dueDate!).getTime() < Date.now()
}

export function TasksTable({
  tasks,
  onEdit,
  onDelete,
  compact = false
}: {
  tasks: Task[]
  onEdit: (task: Task) => void
  onDelete: (id: number) => void
  compact?: boolean
}) {
  return (
    <div className="table-wrap">
      <table className="data-table">
        <thead>
          <tr>
            <th scope="col">Task</th>
            <th scope="col">Status</th>
            <th scope="col">Priority</th>
            <th scope="col">Due</th>
            <th scope="col">
              <span className="sr-only">Actions</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {tasks.map(task => {
            const due = formatDue(task.dueDate)
            return (
              <tr key={task.id}>
                <td>
                  <div className="cell-task">
                    <span className={`pip s-${task.status}`} aria-hidden="true" />
                    <div>
                      <strong>{task.title}</strong>
                      {!compact && <span className="cell-sub">{task.description || 'No description'}</span>}
                    </div>
                  </div>
                </td>
                <td>
                  <StatusBadge status={task.status} />
                </td>
                <td>
                  <PriorityBadge priority={task.priority} />
                </td>
                <td className={isOverdue(task) ? 'cell-due overdue' : 'cell-due'}>
                  {due ?? <span className="muted">—</span>}
                </td>
                <td className="cell-actions">
                  <button
                    className="icon-btn"
                    title="Edit task"
                    aria-label={`Edit ${task.title}`}
                    onClick={() => onEdit(task)}
                  >
                    <Icon name="edit" size={15} />
                  </button>
                  <button
                    className="icon-btn danger"
                    title="Delete task"
                    aria-label={`Delete ${task.title}`}
                    onClick={() => onDelete(task.id)}
                  >
                    <Icon name="trash" size={15} />
                  </button>
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}

export type TaskFilter = 'all' | 'active' | 'completed'

export function TasksView({
  tasks,
  filter,
  onFilter,
  onEdit,
  onDelete,
  onNew,
  loading
}: {
  tasks: Task[]
  filter: TaskFilter
  onFilter: (filter: TaskFilter) => void
  onEdit: (task: Task) => void
  onDelete: (id: number) => void
  onNew: () => void
  loading: boolean
}) {
  const counts = useMemo(
    () => ({
      all: tasks.length,
      active: tasks.filter(task => task.status !== 2).length,
      completed: tasks.filter(task => task.status === 2).length
    }),
    [tasks]
  )

  const filtered = useMemo(
    () =>
      tasks.filter(task =>
        filter === 'all'
          ? true
          : filter === 'completed'
            ? task.status === 2
            : task.status !== 2
      ),
    [tasks, filter]
  )

  const filters: { id: TaskFilter; label: string }[] = [
    { id: 'all', label: 'All' },
    { id: 'active', label: 'Active' },
    { id: 'completed', label: 'Completed' }
  ]

  return (
    <section className="card">
      <header className="card-head">
        <div>
          <h3>All tasks</h3>
          <p>
            {filtered.length} of {tasks.length} tasks shown
          </p>
        </div>
        <div className="segmented" role="tablist" aria-label="Filter tasks">
          {filters.map(item => (
            <button
              key={item.id}
              role="tab"
              aria-selected={filter === item.id}
              className={filter === item.id ? 'segment active' : 'segment'}
              onClick={() => onFilter(item.id)}
            >
              {item.label}
              <span className="segment-count">{counts[item.id]}</span>
            </button>
          ))}
        </div>
      </header>

      {loading ? (
        <div className="table-loading" aria-live="polite">
          <span className="spinner" />
          Loading tasks…
        </div>
      ) : filtered.length === 0 ? (
        <EmptyState
          title={tasks.length === 0 ? 'No tasks yet' : 'Nothing matches this filter'}
          description={
            tasks.length === 0
              ? 'Create your first task to start tracking progress.'
              : 'Try another filter to see the rest of your work.'
          }
          action={
            tasks.length === 0 ? (
              <button className="btn btn-primary" onClick={onNew}>
                <Icon name="plus" size={16} />
                New task
              </button>
            ) : null
          }
        />
      ) : (
        <TasksTable tasks={filtered} onEdit={onEdit} onDelete={onDelete} />
      )}
    </section>
  )
}

