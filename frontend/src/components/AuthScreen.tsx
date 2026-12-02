import type { FormEvent } from 'react'
import logoFull from '../assets/logo-full.webp'
import { Icon } from './ui'

export type AuthMode = 'login' | 'register'

export type AuthForm = { name: string; email: string; password: string }

export function AuthScreen({
  mode,
  form,
  onChange,
  onSubmit,
  onSwitchMode,
  loading,
  error
}: {
  mode: AuthMode
  form: AuthForm
  onChange: (form: AuthForm) => void
  onSubmit: (event: FormEvent) => void
  onSwitchMode: () => void
  loading: boolean
  error: string
}) {
  return (
    <main className="auth">
      <section className="auth-aside">
        <div className="brand-plate">
          <img src={logoFull} alt="TaskFlow" />
        </div>

        <div className="auth-pitch">
          <p className="eyebrow">Task management, simplified</p>
          <h1>
            Run your work
            <br />
            <span>with clarity.</span>
          </h1>
          <p className="auth-lead">
            One workspace for planning, prioritizing and shipping. Track progress in real time
            and move between plans as your team grows.
          </p>
          <ul className="auth-points">
            <li>
              <Icon name="check" size={15} />
              Prioritized task board with due dates
            </li>
            <li>
              <Icon name="check" size={15} />
              MCP tooling for your own agents on Pro
            </li>
            <li>
              <Icon name="check" size={15} />
              Transparent usage and secure checkout
            </li>
          </ul>
        </div>

        <p className="auth-foot">© {new Date().getFullYear()} TaskFlow · All rights reserved</p>
      </section>

      <section className="auth-panel">
        <form className="auth-card" onSubmit={onSubmit}>
          <header>
            <h2>{mode === 'login' ? 'Sign in to your workspace' : 'Create your account'}</h2>
            <p>
              {mode === 'login'
                ? 'Use the email and password on your account.'
                : 'Start free. No card required.'}
            </p>
          </header>

          <div className="field-stack">
            {mode === 'register' && (
              <label>
                Full name
                <input
                  required
                  autoComplete="name"
                  value={form.name}
                  onChange={event => onChange({ ...form, name: event.target.value })}
                  placeholder="Your name"
                />
              </label>
            )}
            <label>
              Work email
              <input
                required
                type="email"
                autoComplete="email"
                value={form.email}
                onChange={event => onChange({ ...form, email: event.target.value })}
                placeholder="you@company.com"
              />
            </label>
            <label>
              Password
              <input
                required
                minLength={8}
                type="password"
                autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
                value={form.password}
                onChange={event => onChange({ ...form, password: event.target.value })}
                placeholder="At least 8 characters"
              />
            </label>
          </div>

          {error && (
            <p className="form-error" role="alert">
              <Icon name="alert" size={15} />
              {error}
            </p>
          )}

          <button className="btn btn-primary btn-block" disabled={loading}>
            {loading ? 'Please wait…' : mode === 'login' ? 'Sign in' : 'Create account'}
          </button>

          <p className="switch-auth">
            {mode === 'login' ? 'New to TaskFlow?' : 'Already have an account?'}{' '}
            <button type="button" className="link-button" onClick={onSwitchMode}>
              {mode === 'login' ? 'Create an account' : 'Sign in'}
            </button>
          </p>
        </form>
        <p className="auth-legal">
          <Icon name="lock" size={13} />
          Secured with short-lived sessions and rotating refresh tokens.
        </p>
      </section>
    </main>
  )
}
