import { useCallback, useEffect, useState } from 'react'
import { isAxiosError } from 'axios'
import { Link } from 'react-router-dom'
import { useAuth } from '../hooks/useAuth'
import { profileApi } from '../api/profileApi'
import { productApi } from '../api/productApi'
import { useNotifications } from '../hooks/useNotifications'
import { Feedback, Page } from './Page'
import { requireData, useAction, usePageData } from './pageState'

export function Dashboard() {
  const { notifications, loading, error, fetchNotifications, markAsRead } = useNotifications()
  const action = useAction()
  useEffect(() => { void fetchNotifications() }, [fetchNotifications])

  return <Page title="Customer dashboard">
    <div className="actions"><Link to="/products">Browse products</Link><Link to="/applications">Track applications</Link><Link to="/profile">Manage profile</Link></div>
    <section className="panel">
      <h2>Notifications</h2>
      <Feedback loading={loading} error={action.error || error} />
      {!loading && !error && notifications.length === 0 && <p>No notifications yet.</p>}
      <ul className="records">{notifications.map(item => <li key={item.id}>
        <strong>{item.title}</strong>
        {item.type === 'ApplicationRejected' && <p>
          {item.message} {item.referenceId && <Link to={'/applications/' + item.referenceId}>View application</Link>}
        </p>}
        {!item.isRead && <button disabled={action.busy} onClick={() => void action.run(() => markAsRead(item.id))}>Mark read</button>}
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
  const { user } = useAuth()
  const statuses = ['Salaried', 'Self-employed', 'Student', 'Retired', 'Unemployed', 'Homemaker', 'Other']
  const [selection, setSelection] = useState<string>()
  const employment = selection ?? profile?.employmentStatus ?? ''
  const working = employment === 'Salaried' || employment === 'Self-employed'
  const fields = [
    ['firstName', 'First name'], ['lastName', 'Last name'], ['phoneNumber', 'Phone'],
    ['dateOfBirth', 'Date of birth'], ['addressLine1', 'Address'], ['addressLine2', 'Address line 2'],
    ['city', 'City'], ['state', 'State'], ['postalCode', 'Postal code'], ['country', 'Country'],
  ] as const

  return <Page title="Customer profile">
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    {profile && !profile.isComplete && <p>Complete the required fields before submitting an application.</p>}
    {!state.loading && !state.error && <form className="panel form-grid" autoComplete="off" onSubmit={event => {
      event.preventDefault()
      const values = new FormData(event.currentTarget)
      const text = (name: string) => String(values.get(name) ?? '').trim()
      const save = profile ? profileApi.updateProfile : profileApi.createProfile
      void action.run(async () => {
        await save({
          firstName: text('firstName'), lastName: text('lastName'), phoneNumber: text('phoneNumber'),
          dateOfBirth: text('dateOfBirth'), addressLine1: text('addressLine1'), addressLine2: text('addressLine2') || undefined,
          city: text('city'), state: text('state'), country: text('country'), postalCode: text('postalCode'),
          employmentStatus: employment, occupation: text('occupation') || undefined,
          annualIncome: text('annualIncome') ? Number(text('annualIncome')) : undefined,
          aadhaarNumber: text('aadhaarNumber') || undefined,
          panNumber: text('clearPan') ? '' : text('panNumber').toUpperCase() || undefined,
        })
        setSelection(undefined)
        state.reload()
      }, 'Profile saved.')
    }}>
      <label>Registered email<input type="email" value={profile?.email ?? user?.email ?? ''} readOnly /></label>
      <div className="form-grid sm:grid-cols-2">
        {fields.map(([name, label]) => <label key={name}>{label}{name === 'addressLine2' && ' (optional)'}
          <input name={name} required={name !== 'addressLine2'} readOnly={name === 'country'}
            type={name === 'dateOfBirth' ? 'date' : name === 'phoneNumber' ? 'tel' : 'text'}
            defaultValue={name === 'country' ? 'India' : name === 'dateOfBirth' ? profile?.dateOfBirth?.slice(0, 10) : profile?.[name] ?? ''} />
        </label>)}
      </div>
      <h2>Employment</h2>
      <div className="form-grid sm:grid-cols-2">
        <label>Employment status<select name="employmentStatus" required value={statuses.includes(employment) ? employment : ''}
          onChange={e => setSelection(e.target.value)}>
          <option value="">Select…</option>
          {statuses.map(status => <option key={status}>{status}</option>)}
        </select></label>
        {(working || employment === 'Other') && <label>Occupation{!working && ' (optional)'}
          <input name="occupation" maxLength={100} required={working} defaultValue={profile?.occupation ?? ''} /></label>}
        <label>Annual income (₹){!working && ' (optional)'}
          <input name="annualIncome" type="number" min="0" step="0.01" required={working} defaultValue={profile?.annualIncome ?? ''} />
        </label>
      </div>
      <h2>Identity Information</h2>
      <div className="form-grid sm:grid-cols-2">
        <label>Aadhaar (required){profile?.maskedAadhaar && ' · ' + profile.maskedAadhaar}
          <input name="aadhaarNumber" inputMode="numeric" required={!profile?.maskedAadhaar}
            pattern="[0-9]{12}" maxLength={12} placeholder={profile?.maskedAadhaar ? 'Replace saved number' : '12 digits'} />
        </label>
        <label>PAN (optional){profile?.maskedPan && ' · ' + profile.maskedPan}
          <input name="panNumber" pattern="[a-zA-Z]{5}[0-9]{4}[a-zA-Z]" maxLength={10} className="uppercase" />
        </label>
      </div>
      {profile?.maskedPan && <label>Remove saved PAN<select name="clearPan"><option value="">No</option><option value="yes">Yes</option></select></label>}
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
