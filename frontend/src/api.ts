import type { AdminPayment, AuthResponse, LoginRequest, PaymentIntentResponse, PaymentStatus, RefundResponse, RegisterRequest, SubscriptionStatus, Task, TaskRequest } from './types'

// Empty by default so the browser calls same-origin /api/*: Vite proxies it in
// development, and the deployed host rewrites /api/* to the API (see vercel.json).
const API_URL = (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '')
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

let sessionExpiredHandler: (() => void) | null = null

/** Called once when the refresh token is rejected and the session is gone. */
export function setSessionExpiredHandler(handler: (() => void) | null) {
  sessionExpiredHandler = handler
}

let refreshInFlight: Promise<AuthResponse | null> | null = null

/**
 * Exchange the stored refresh token for a new token pair.
 * The backend rotates refresh tokens and revokes the whole family on reuse,
 * so every concurrent 401 must share a single in-flight refresh.
 */
function refreshSession(): Promise<AuthResponse | null> {
  if (refreshInFlight) return refreshInFlight

  const current = getStoredAuth()
  if (!current?.refreshToken) return Promise.resolve(null)

  refreshInFlight = (async () => {
    try {
      const response = await fetch(`${API_URL}/api/Auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: current.refreshToken })
      })

      if (!response.ok) {
        saveAuth(null)
        sessionExpiredHandler?.()
        return null
      }

      const next = (await response.json()) as AuthResponse
      saveAuth(next)
      return next
    } catch {
      return null
    } finally {
      refreshInFlight = null
    }
  })()

  return refreshInFlight
}

async function request<T>(path: string, options: RequestInit = {}, allowRefresh = true): Promise<T> {
  const auth = getStoredAuth()
  const headers = new Headers(options.headers)
  headers.set('Content-Type', 'application/json')
  if (auth?.accessToken) headers.set('Authorization', `Bearer ${auth.accessToken}`)

  const response = await fetch(`${API_URL}${path}`, { ...options, headers })

  if (response.status === 401 && allowRefresh && !path.startsWith('/api/Auth/')) {
    const refreshed = await refreshSession()
    if (refreshed) return request<T>(path, options, false)
    throw new Error('Your session expired. Please sign in again.')
  }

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
  getSubscription: () => request<SubscriptionStatus>('/api/Subscription/me'),
  createTask: (data: TaskRequest) => request<Task>('/api/Task', { method: 'POST', body: JSON.stringify(data) }),
  updateTask: (id: number, data: TaskRequest) => request<Task>(`/api/Task/${id}`, { method: 'PUT', body: JSON.stringify(data) }),
  deleteTask: (id: number) => request<void>(`/api/Task/${id}`, { method: 'DELETE' }),
  createPayment: (plan: 'Pro', idempotencyKey: string) => request<PaymentIntentResponse>('/api/Payments', {
    method: 'POST',
    headers: { 'Idempotency-Key': idempotencyKey },
    body: JSON.stringify({ plan })
  }),
  getPayment: (id: number) => request<PaymentStatus>(`/api/Payments/${id}`),
  getPayments: () => request<AdminPayment[]>('/api/Payments'),
  refundPayment: (id: number, reason?: string) => request<RefundResponse>(`/api/Payments/${id}/refund`, {
    method: 'POST',
    body: JSON.stringify({ reason })
  })
}
