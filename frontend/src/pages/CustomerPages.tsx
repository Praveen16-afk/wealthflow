import { useCallback } from 'react'
import { isAxiosError } from 'axios'
import { Link } from 'react-router-dom'
import { profileApi } from '../api/profileApi'
import { productApi } from '../api/productApi'
import { notificationApi } from '../api/notificationApi'
import { useNotifications } from '../hooks/useNotifications'
import { Feedback, Page } from './Page'
import { requireData, useAction, usePageData } from './pageState'

export function Dashboard() {
  const { fetchUnreadCount, fetchNotifications } = useNotifications()
  const load = useCallback(async () => requireData(await notificationApi.getNotifications()).items, [])
  const state = usePageData(load)
  const action = useAction()

  return <Page title="Customer dashboard">
    <div className="actions"><Link to="/products">Browse products</Link><Link to="/applications">Track applications</Link><Link to="/profile">Manage profile</Link></div>
    <section className="panel">
      <h2>Notifications</h2>
      <Feedback {...state} error={action.error || state.error} message={action.message} />
      {state.data?.length === 0 && <p>No notifications yet.</p>}
      <ul className="records">{state.data?.map(item => <li key={item.id}>
        <strong>{item.title}</strong>
        {!item.isRead && <button disabled={action.busy} onClick={() => void action.run(async () => {
          await notificationApi.markAsRead(item.id)
          await Promise.all([fetchUnreadCount(), fetchNotifications()])
          state.reload()
        })}>Mark read</button>}
      </li>)}</ul>
    </section>
  </Page>
}

export function Profile() {
  const load = useCallback(async () => {
    try {
      return requireData(await profileApi.getProfile())
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 404) return null
      throw error
    }
  }, [])
  const state = usePageData(load)
  const action = useAction()
  const profile = state.data
  const fields = [
    ['firstName', 'First name'], ['lastName', 'Last name'], ['phoneNumber', 'Phone'],
    ['dateOfBirth', 'Date of birth'], ['addressLine1', 'Address'], ['addressLine2', 'Address line 2'],
    ['city', 'City'], ['state', 'State'], ['postalCode', 'Postal code'], ['country', 'Country'],
    ['employmentStatus', 'Employment status'], ['annualIncome', 'Annual income'],
  ] as const

  return <Page title="Customer profile">
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    <p className="page-note">All profile fields are required.</p>
    {!state.loading && !state.error && <form className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const values = new FormData(event.currentTarget)
      const firstName = String(values.get('firstName')).trim()
      const lastName = String(values.get('lastName')).trim()
      const details = Object.fromEntries(fields.slice(2).map(([name]) => {
        const value = String(values.get(name) ?? '').trim()
        return [name, value && name === 'annualIncome' ? Number(value) : value || undefined]
      }))
      const save = profile ? profileApi.updateProfile : profileApi.createProfile
      void action.run(async () => {
        await save({ ...details, firstName, lastName })
        state.reload()
      }, 'Profile saved.')
    }}>
      {fields.map(([name, label]) => <label key={name}>{label}
        <input name={name} required
          type={name === 'dateOfBirth' ? 'date' : name === 'annualIncome' ? 'number' : 'text'}
          min={name === 'annualIncome' ? 0 : undefined} step={name === 'annualIncome' ? '0.01' : undefined}
          defaultValue={name === 'dateOfBirth' ? profile?.dateOfBirth?.slice(0, 10) : profile?.[name] ?? ''} />
      </label>)}
      <button disabled={action.busy}>Save profile</button>
    </form>}
  </Page>
}

export function Products() {
  const load = useCallback(async () => requireData(await productApi.getProducts()).items, [])
  const state = usePageData(load)
  return <Page title="Banking products">
    <p className="page-note">Product information is for this demonstration.</p>
    <Feedback {...state} />
    {state.data?.length === 0 && <p>No products available.</p>}
    <div className="card-grid">{state.data?.map(product => <article className="panel" key={product.id}>
      <h2>{product.name}</h2><p>{product.category}</p>
      {product.isActive && <Link to={'/applications/new?product=' + product.id}>Start application</Link>}
    </article>)}</div>
  </Page>
}

export function CustomerList() {
  const load = useCallback(async () => requireData(await profileApi.getAllProfiles()).items, [])
  const state = usePageData(load)
  return <Page title="Customer profiles">
    <Feedback {...state} />
    {state.data?.length === 0 && <p>No customer profiles yet.</p>}
    <ul className="records">{state.data?.map(user => <li key={user.userId}>
      <strong>{user.firstName} {user.lastName}</strong><p>{user.email}</p>
    </li>)}</ul>
  </Page>
}
