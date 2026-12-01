import type { AuthResponse, LoginRequest, RegisterRequest, SubscriptionStatus, Task, TaskRequest } from './types'

const API_URL = (
  import.meta.env.VITE_API_URL ??
  (import.meta.env.DEV ? '' : 'https://localhost:7276')
).replace(/\/$/, '')
const AUTH_KEY = 'taskflow.auth'

export function getStoredAuth(): AuthResponse | null {
  const value = localStorage.getItem(AUTH_KEY)
  if (!value) return null
  try {
    return JSON.parse(value) as AuthResponse
  } catch {
    localStorage.removeItem(AUTH_KEY)
    return null
  }
}

export function saveAuth(auth: AuthResponse | null) {
  if (auth) localStorage.setItem(AUTH_KEY, JSON.stringify(auth))
  else localStorage.removeItem(AUTH_KEY)
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const auth = getStoredAuth()
  const headers = new Headers(options.headers)
  headers.set('Content-Type', 'application/json')
  if (auth?.accessToken) headers.set('Authorization', `Bearer ${auth.accessToken}`)

  const response = await fetch(`${API_URL}${path}`, { ...options, headers })
  if (response.status === 204) return undefined as T

  const body = await response.json().catch(() => null)
  if (!response.ok) {
    const message = body?.message ?? body?.title ?? `Request failed (${response.status})`
    throw new Error(message)
  }
  return body as T
}

export const api = {
  login: (data: LoginRequest) => request<AuthResponse>('/api/Auth/login', { method: 'POST', body: JSON.stringify(data) }),
  register: (data: RegisterRequest) => request<AuthResponse>('/api/Auth/register', { method: 'POST', body: JSON.stringify(data) }),
  getTasks: () => request<Task[]>('/api/Task'),
  getSubscription: () => request<SubscriptionStatus>('/Subscription/me'),
  createTask: (data: TaskRequest) => request<Task>('/api/Task', { method: 'POST', body: JSON.stringify(data) }),
  updateTask: (id: number, data: TaskRequest) => request<Task>(`/api/Task/${id}`, { method: 'PUT', body: JSON.stringify(data) }),
  deleteTask: (id: number) => request<void>(`/api/Task/${id}`, { method: 'DELETE' })
}
