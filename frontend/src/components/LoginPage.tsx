import { useState, type FormEvent } from 'react'
import type { AuthCredentialsInput } from '../types/ticket'

interface LoginPageProps {
  onLogin: (input: AuthCredentialsInput) => Promise<void>
  onRegister: (input: AuthCredentialsInput) => Promise<void>
  onContinueReadOnly: () => void
}

export function LoginPage({
  onLogin,
  onRegister,
  onContinueReadOnly,
}: LoginPageProps) {
  const [mode, setMode] = useState<'login' | 'register'>('login')
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)

    const trimmedUser = username.trim()
    if (mode === 'login') {
      if (!trimmedUser) {
        setError('Please enter your username.')
        return
      }
      if (!password) {
        setError('Please enter your password.')
        return
      }
    } else {
      if (trimmedUser.length < 3) {
        setError('Username must be at least 3 characters.')
        return
      }
      if (!/^[a-zA-Z0-9._-]+$/.test(trimmedUser)) {
        setError(
          'Username can only contain letters, digits, dots, underscores, or hyphens.',
        )
        return
      }
      if (password.length < 8) {
        setError('Password must be at least 8 characters.')
        return
      }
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
    <div className="login-page">
      <div className="login-shell">
        <section className="login-hero" aria-label="Product overview">
          <div className="brand-pill">
            <span className="brand-dot" aria-hidden="true" />
            Support Operations Workspace
          </div>

          <h1>Resolve customer tickets faster, together.</h1>
          <p className="hero-copy">
            Track incoming support requests, monitor live status and priority
            breakdowns from SQL Server, and keep every update protected behind
            authenticated sessions.
          </p>

          <ul className="hero-highlights">
            <li>
              <span className="highlight-icon" aria-hidden="true">
                ✓
              </span>
              <span>HttpOnly JWT cookie authentication with CSRF protection</span>
            </li>
            <li>
              <span className="highlight-icon" aria-hidden="true">
                ✓
              </span>
              <span>Database-aggregated status and priority analytics</span>
            </li>
            <li>
              <span className="highlight-icon" aria-hidden="true">
                ✓
              </span>
              <span>Instant search, filtering, and paginated ticket triage</span>
            </li>
          </ul>
        </section>

        <section className="login-card" aria-label="Sign in form">
          <div className="login-card-top">
            <h2>
              {mode === 'login' ? 'Welcome back' : 'Create your agent account'}
            </h2>
            <p className="muted">
              {mode === 'login'
                ? 'Sign in to create, update, and close support tickets.'
                : 'Register a support account to start managing tickets.'}
            </p>
          </div>

          <div className="segmented-tabs" role="tablist" aria-label="Auth mode">
            <button
              type="button"
              role="tab"
              aria-selected={mode === 'login'}
              className={`segmented-tab ${mode === 'login' ? 'active' : ''}`}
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
              className={`segmented-tab ${mode === 'register' ? 'active' : ''}`}
              onClick={() => {
                setMode('register')
                setError(null)
              }}
            >
              Create Account
            </button>
          </div>

          <form className="login-form" onSubmit={handleSubmit} noValidate>
            <div className="field">
              <label htmlFor="login-username">Username</label>
              <input
                id="login-username"
                type="text"
                autoComplete="username"
                value={username}
                placeholder="e.g., support.agent"
                onChange={(e) => {
                  setUsername(e.target.value)
                  if (error) setError(null)
                }}
                disabled={submitting}
              />
            </div>

            <div className="field">
              <label htmlFor="login-password">Password</label>
              <div className="password-input-wrap">
                <input
                  id="login-password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete={
                    mode === 'login' ? 'current-password' : 'new-password'
                  }
                  value={password}
                  placeholder={
                    mode === 'login'
                      ? 'Enter your password'
                      : 'Minimum 8 characters'
                  }
                  onChange={(e) => {
                    setPassword(e.target.value)
                    if (error) setError(null)
                  }}
                  disabled={submitting}
                />
                <button
                  type="button"
                  className="password-toggle"
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  onClick={() => setShowPassword((prev) => !prev)}
                  disabled={submitting}
                >
                  {showPassword ? 'Hide' : 'Show'}
                </button>
              </div>
            </div>

            {error && (
              <div className="error-banner" role="alert">
                {error}
              </div>
            )}

            <button
              type="submit"
              className="btn-primary btn-lg"
              disabled={submitting}
            >
              {submitting
                ? 'Signing in...'
                : mode === 'login'
                  ? 'Sign In to Workspace'
                  : 'Create Account & Sign In'}
            </button>
          </form>

          <div className="login-divider">
            <span>or</span>
          </div>

          <button
            type="button"
            className="btn-ghost btn-full"
            onClick={onContinueReadOnly}
            disabled={submitting}
          >
            Browse Tickets (Read-Only) →
          </button>
        </section>
      </div>
    </div>
  )
}
