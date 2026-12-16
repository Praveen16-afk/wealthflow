import { useLayoutEffect, useState, useSyncExternalStore } from 'react'
import { useTheme } from '../contexts/ThemeContext'
import { isAxiosError } from 'axios'
import { Turnstile } from '@marsidev/react-turnstile'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { authApi } from '../api/authApi'
import type { SignInRole } from '../api/authApi'
import { useAuth } from '../hooks/useAuth'
import { homeForRole } from '../components/layout/ProtectedRoute'
import { Feedback, Page } from './Page'
import { requireData, useAction } from './pageState'
import { pendingEmailKey } from './VerifyEmailPage'

// The flexible Turnstile widget needs 300px inside the padded sign-in card.
const narrowScreen = window.matchMedia('(max-width: 374px)')
function subscribeToWidth(update: () => void) {
  narrowScreen.addEventListener('change', update)
  return () => narrowScreen.removeEventListener('change', update)
}

export function Landing() {
  const { user } = useAuth()
  return <main className="public-page">
    <Page publicHeader title="WealthFlow">
      <p>Browse banking products, apply online, and follow your applications in one place.</p>
      <p className="page-note">Banking demonstration. Use synthetic information and documents only.</p>
      <div className="actions">
        {user ? <Link to={homeForRole(user.roles)}>Open dashboard</Link> : <>
          <Link to="/login">Sign in</Link>
          <Link to="/register">Create an account</Link>
        </>}
      </div>
    </Page>
  </main>
}

export function SignIn({ register = false }: { register?: boolean }) {
  const { user, loading, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const action = useAction()
  const siteKey = import.meta.env.VITE_TURNSTILE_SITE_KEY
  const captchaAction = register
    ? import.meta.env.VITE_TURNSTILE_REGISTER_ACTION || 'register'
    : import.meta.env.VITE_TURNSTILE_LOGIN_ACTION || 'login'
  const [captchaToken, setCaptchaToken] = useState('')
  const [captchaRevision, setCaptchaRevision] = useState(0)
  const [captchaError, setCaptchaError] = useState('')

  const { theme } = useTheme()
  const compact = useSyncExternalStore(subscribeToWidth, () => narrowScreen.matches)
  const widgetSize = compact ? 'compact' : 'flexible'
  // Wait for a fresh token whenever Turnstile redraws the widget.
  useLayoutEffect(() => { setCaptchaToken('') }, [theme, widgetSize])

  function openVerification(challengeId: string, message: string, issued: boolean) {
    sessionStorage.setItem(pendingEmailKey, JSON.stringify({
      challengeId, message, sentAt: issued ? Date.now() : undefined,
    }))
    navigate('/verify-email')
  }
  if (loading) return <Feedback loading />
  if (user) return <Navigate to={homeForRole(user.roles)} replace />

  return <main className="public-page">
    <Page publicHeader title={register ? 'Create your account' : 'Sign in'}>
      <Feedback error={action.error || captchaError || (!siteKey ? 'The security check is temporarily unavailable.' : '')}
        message={location.state?.emailVerified ? 'Email verified. Sign in to continue.' : ''} />
      <form className="panel form-grid" onSubmit={event => {
        event.preventDefault()
        const fields = new FormData(event.currentTarget)
        const email = String(fields.get('email'))
        const password = String(fields.get('password'))
        if (!captchaToken) return
        void action.run(async () => {
          try {
            if (register) {
              const response = await authApi.register({
                email, password, confirmPassword: String(fields.get('confirmation')), captchaToken,
              })
              const pending = requireData(response)
              openVerification(pending.challengeId, response.message, true)
            } else {
              await login(email, password, String(fields.get('role')) as SignInRole, captchaToken)
            }
          } catch (error) {
            const pending = isAxiosError(error) && error.response?.status === 403
              ? error.response.data?.data : null
            if (typeof pending?.challengeId !== 'string') throw error
            openVerification(pending.challengeId, 'Verify your email before signing in.', false)
          } finally {
            setCaptchaToken('')
            setCaptchaRevision(revision => revision + 1)
          }
        })
      }}>
        {!register && <label>Sign in as<select name="role" defaultValue="Customer" required>
          <option value="Customer">Customer</option>
          <option value="Admin">Admin</option>
          <option value="SupportAgent">Support agent</option>
        </select></label>}
        <label>Email<input type="email" name="email" autoComplete="username" required /></label>
        <label>Password<input type="password" name="password" autoComplete={register ? 'new-password' : 'current-password'} required /></label>
        {register && <label>Confirm password<input type="password" name="confirmation" autoComplete="new-password" required /></label>}
        {siteKey && <Turnstile key={captchaRevision + widgetSize} siteKey={siteKey}
          options={{ action: captchaAction, size: widgetSize, theme }}
          onSuccess={token => { setCaptchaToken(token); setCaptchaError('') }}
          onExpire={() => { setCaptchaToken(''); setCaptchaRevision(revision => revision + 1) }}
          onError={() => { setCaptchaToken(''); setCaptchaError('The security check could not load. Try refreshing the page.') }} />}
        <button disabled={action.busy || !captchaToken}>{register ? 'Create account' : 'Sign in'}</button>
      </form>
      <Link to={register ? '/login' : '/register'}>{register ? 'Already registered? Sign in' : 'Create a customer account'}</Link>
    </Page>
  </main>
}
