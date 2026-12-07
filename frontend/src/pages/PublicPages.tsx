import { Link, Navigate } from 'react-router-dom'
import type { SignInRole } from '../api/authApi'
import { useAuth } from '../hooks/useAuth'
import { homeForRole } from '../components/layout/ProtectedRoute'
import { Feedback, Page } from './Page'
import { useAction } from './pageState'

export function Landing() {
  const { user } = useAuth()
  return <main className="public-page">
    <Page title="WealthFlow">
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
  const { user, loading, login, register: createAccount } = useAuth()
  const action = useAction()
  if (loading) return <Feedback loading />
  if (user) return <Navigate to={homeForRole(user.roles)} replace />

  return <main className="public-page">
    <Page title={register ? 'Create your account' : 'Sign in'}>
      <Feedback error={action.error} />
      <form className="panel form-grid" onSubmit={event => {
        event.preventDefault()
        const fields = new FormData(event.currentTarget)
        const email = String(fields.get('email'))
        const password = String(fields.get('password'))
        void action.run(() => register
          ? createAccount(email, password, String(fields.get('confirmation')))
          : login(email, password, String(fields.get('role')) as SignInRole))
      }}>
        {!register && <label>Sign in as<select name="role" defaultValue="Customer" required>
          <option value="Customer">Customer</option>
          <option value="Admin">Admin</option>
          <option value="SupportAgent">Support agent</option>
        </select></label>}
        <label>Email<input type="email" name="email" autoComplete="username" required /></label>
        <label>Password<input type="password" name="password" autoComplete={register ? 'new-password' : 'current-password'} required /></label>
        {register && <label>Confirm password<input type="password" name="confirmation" autoComplete="new-password" required /></label>}
        <button disabled={action.busy}>{register ? 'Create account' : 'Sign in'}</button>
      </form>
      <Link to={register ? '/login' : '/register'}>{register ? 'Already registered? Sign in' : 'Create a customer account'}</Link>
    </Page>
  </main>
}
