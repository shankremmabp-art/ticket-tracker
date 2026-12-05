import { useState, type FormEvent } from 'react'
import type { AuthCredentialsInput, AuthUser } from '../types/ticket'

interface AuthPanelProps {
  user: AuthUser | null
  loading: boolean
  onLogin: (input: AuthCredentialsInput) => Promise<void>
  onRegister: (input: AuthCredentialsInput) => Promise<void>
  onLogout: () => Promise<void>
}

export function AuthPanel({
  user,
  loading,
  onLogin,
  onRegister,
  onLogout,
}: AuthPanelProps) {
  const [mode, setMode] = useState<'login' | 'register'>('login')
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  if (loading) {
    return (
      <section className="card auth-card" aria-label="Authentication">
        <p className="muted">Checking session...</p>
      </section>
    )
  }

  if (user) {
    return (
      <section className="card auth-card" aria-label="Signed-in user">
        <div className="auth-signed-in">
          <div>
            <span className="auth-status-dot" aria-hidden="true" />
            <strong>@{user.username}</strong>
            <span className="muted"> ({user.role})</span>
          </div>
          <button
            type="button"
            className="btn-ghost"
            disabled={submitting}
            onClick={() => {
              setSubmitting(true)
              void onLogout().finally(() => setSubmitting(false))
            }}
          >
            {submitting ? 'Signing out...' : 'Sign Out'}
          </button>
        </div>
      </section>
    )
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)

    const trimmedUser = username.trim()
    if (trimmedUser.length < 3) {
      setError('Username must be at least 3 characters.')
      return
    }
    if (password.length < 8) {
      setError('Password must be at least 8 characters.')
      return
    }

    setSubmitting(true)
    try {
      if (mode === 'login') {
        await onLogin({ username: trimmedUser, password })
      } else {
        await onRegister({ username: trimmedUser, password })
      }
      setUsername('')
      setPassword('')
    } catch (err) {
      setError(
        err instanceof Error ? err.message : 'Authentication request failed.',
      )
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <section className="card auth-card" aria-label="Sign in">
      <div className="auth-header">
        <div>
          <h2>{mode === 'login' ? 'Sign In' : 'Create Account'}</h2>
          <p className="muted">
            Sign in to create, update, or delete tickets.
          </p>
        </div>
        <div className="auth-tabs" role="tablist">
          <button
            type="button"
            role="tab"
            aria-selected={mode === 'login'}
            className={mode === 'login' ? 'btn-primary' : 'btn-ghost'}
            onClick={() => {
              setMode('login')
              setError(null)
            }}
          >
            Sign In
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={mode === 'register'}
            className={mode === 'register' ? 'btn-primary' : 'btn-ghost'}
            onClick={() => {
              setMode('register')
              setError(null)
            }}
          >
            Register
          </button>
        </div>
      </div>

      <form className="auth-form" onSubmit={handleSubmit} noValidate>
        <div className="auth-inputs">
          <div className="field">
            <label htmlFor="auth-username">Username</label>
            <input
              id="auth-username"
              type="text"
              autoComplete="username"
              value={username}
              placeholder="e.g., support.agent"
              onChange={(e) => setUsername(e.target.value)}
              disabled={submitting}
            />
          </div>

          <div className="field">
            <label htmlFor="auth-password">Password (min 8 chars)</label>
            <input
              id="auth-password"
              type="password"
              autoComplete={
                mode === 'login' ? 'current-password' : 'new-password'
              }
              value={password}
              placeholder="Enter password"
              onChange={(e) => setPassword(e.target.value)}
              disabled={submitting}
            />
          </div>

          <button type="submit" className="btn-primary" disabled={submitting}>
            {submitting
              ? 'Please wait...'
              : mode === 'login'
                ? 'Sign In'
                : 'Create Account'}
          </button>
        </div>

        {error && (
          <div className="error-banner" role="alert">
            {error}
          </div>
        )}
      </form>
    </section>
  )
}
