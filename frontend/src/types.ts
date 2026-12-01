export type TaskStatus = 0 | 1 | 2 | 3
export type TaskPriority = 0 | 1 | 2 | 3

export interface Task {
  id: number
  title: string
  description?: string | null
  status: TaskStatus
  priority: TaskPriority
  createdAt: string
  dueDate?: string | null
}

export interface AuthResponse {
  userId: number
  name: string
  email: string
  role: string
  accessToken: string
  refreshToken: string
  accessTokenExpiresAt: string
  refreshTokenExpiresAt: string
}

export interface LoginRequest {
  email: string
  password: string
}

export interface RegisterRequest extends LoginRequest {
  name: string
}

export interface TaskRequest {
  title: string
  description: string
  status: TaskStatus
  priority: TaskPriority
  dueDate: string | null
}

export interface SubscriptionStatus {
  plan: string
  planName: string
  status: string
  activeTaskCount: number
  activeTaskLimit: number
  mcpEnabled: boolean
  mcpUsage: number
  mcpMonthlyLimit: number
  endsAt: string | null
}
