import type { SubscriptionStatus, Task } from '../types'
import { TasksTable } from './TasksView'
import { EmptyState, Icon, Kpi, PlanCard } from './ui'
import type { View } from './Sidebar'

export function OverviewView({
  tasks,
  subscription,
  loading,
  onNavigate,
  onNew,
  onEdit,
  onDelete,
  onUpgrade,
  upgrading
}: {
  tasks: Task[]
  subscription: SubscriptionStatus | null
  loading: boolean
  onNavigate: (view: View) => void
  onNew: () => void
  onEdit: (task: Task) => void
  onDelete: (id: number) => void
  onUpgrade: () => void
  upgrading: boolean
}) {
  const completed = tasks.filter(task => task.status === 2).length
  const inProgress = tasks.filter(task => task.status === 1).length
  const overdue = tasks.filter(
    task => task.dueDate && task.status !== 2 && task.status !== 3 && new Date(task.dueDate).getTime() < Date.now()
  ).length
  const completionRate = tasks.length ? Math.round((completed / tasks.length) * 100) : 0

  return (
    <>
      <div className="kpi-grid">
        <Kpi label="Total tasks" value={tasks.length} note="Across your workspace" icon="tasks" />
        <Kpi label="In progress" value={inProgress} note="Currently being worked on" icon="activity" tone="primary" />
        <Kpi label="Completed" value={completed} note={`${completionRate}% completion rate`} icon="check" tone="success" />
        <Kpi
          label="Overdue"
          value={overdue}
          note={overdue ? 'Needs attention today' : 'Nothing overdue'}
          icon="clock"
          tone={overdue ? 'warning' : 'neutral'}
        />
      </div>

      <div className="overview-grid">
        <section className="card">
          <header className="card-head">
            <div>
              <h3>Recent tasks</h3>
              <p>Newest items in your workspace</p>
            </div>
            <button className="btn btn-ghost" onClick={() => onNavigate('tasks')}>
              View all
              <Icon name="arrow" size={15} />
            </button>
          </header>

          {loading ? (
            <div className="table-loading">
              <span className="spinner" />
              Loading tasks…
            </div>
          ) : tasks.length === 0 ? (
            <EmptyState
              title="No tasks yet"
              description="Create your first task and it will show up here."
              action={
                <button className="btn btn-primary" onClick={onNew}>
                  <Icon name="plus" size={16} />
                  New task
                </button>
              }
            />
          ) : (
            <TasksTable tasks={tasks.slice(0, 6)} onEdit={onEdit} onDelete={onDelete} compact />
          )}
        </section>

        <PlanCard subscription={subscription} onUpgrade={onUpgrade} upgrading={upgrading} />
      </div>
    </>
  )
}
