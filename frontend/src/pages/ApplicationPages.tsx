import { useCallback, useState } from 'react'
import { isAxiosError } from 'axios'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { applicationApi } from '../api/applicationApi'
import type { AdminApplicationDetailDto, ApplicationDto, ReviewApplicationRequest } from '../api/applicationApi'
import { documentApi } from '../api/documentApi'
import { profileApi } from '../api/profileApi'
import { ProductFields, readProductFields } from '../components/domain/ProductFields'
import { productApi } from '../api/productApi'
import { emptyOtp, OtpInput, useOtpCountdown } from '../components/common/OtpInput'
import { DocumentUpload } from '../components/domain/DocumentUpload'
import { Feedback, Page } from './Page'
import { requireData, useAction, usePageData } from './pageState'

export function ApplicationList({ admin = false }: { admin?: boolean }) {
  const [page, setPage] = useState(1)
  const load = useCallback(async () => requireData(await (admin
    ? applicationApi.getAllApplications({ pageNumber: page })
    : applicationApi.getApplications({ pageNumber: page }))), [admin, page])
  const state = usePageData(load)
  return <Page title={admin ? 'Application review' : 'My applications'}>
    {!admin && <Link to="/products">Start an application</Link>}
    <Feedback {...state} />
    {state.data?.items.length === 0 && <p>No applications found.</p>}
    <ul className="records">{state.data?.items.map(item => <li key={item.id}>
      <Link to={(admin ? '/admin/applications/' : '/applications/') + item.id}>{item.productName} · {item.referenceNumber}</Link>
      <p>{item.statusDisplay}</p>
      {item.status === 'Rejected' && item.adminRemarks && <p>Rejection reason: {item.adminRemarks}</p>}
    </li>)}</ul>
    <div className="actions">
      {state.data?.hasPreviousPage && <button disabled={state.loading} onClick={() => setPage(page - 1)}>Previous</button>}
      {state.data?.hasNextPage && <button disabled={state.loading} onClick={() => setPage(page + 1)}>Next</button>}
    </div>
  </Page>
}

function EmploymentSummary({ employmentStatus, occupation, annualIncome }: {
  employmentStatus?: string | null; occupation?: string | null; annualIncome?: number | null
}) {
  return <p className="page-note">
    Employment: {employmentStatus || '—'} · Occupation: {occupation || '—'} · Annual income: {annualIncome == null ? '—' : '₹' + annualIncome.toLocaleString('en-IN')}
  </p>
}

export function NewApplication() {
  const [query] = useSearchParams()
  const productId = query.get('product') ?? ''
  const navigate = useNavigate()
  const load = useCallback(async () => {
    if (!productId) return null
    const product = requireData(await productApi.getProduct(productId))
    try {
      return { product, profile: requireData(await profileApi.getProfile()) }
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 404) return { product, profile: null }
      throw error
    }
  }, [productId])
  const state = usePageData(load)
  const action = useAction()
  const product = state.data?.product
  const profile = state.data?.profile

  return <Page title={product ? 'Apply for ' + product.name : 'New application'}>
    <Feedback {...state} error={action.error || state.error} />
    {!productId && <Link to="/products">Choose a banking product</Link>}
    {product?.description && <p>{product.description}</p>}
    {product?.eligibilityRequirements && <p>{product.eligibilityRequirements}</p>}
    {product && !profile && <p>Create a customer profile to save a draft.</p>}
    {product?.isActive && profile && <form key={product.id} className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const form = event.currentTarget
      void action.run(async () => {
        const productDetails = readProductFields(product.code, form)
        const draft = requireData(await applicationApi.createApplication({ productId: product.id, productDetails }))
        navigate('/applications/' + draft.id)
      })
    }}>
      {['PLOAN-001', 'CC-001'].includes(product.code) && <EmploymentSummary {...profile} />}
      <ProductFields code={product.code} employment={profile.employmentStatus} />
      <p className="page-note">You can save incomplete details. Complete all required fields and upload at least one document before submission.</p>
      <button disabled={action.busy}>Create draft</button>
    </form>}
    <Link to="/profile">Manage your profile</Link>
  </Page>
}

export function ApplicationDetail({ admin = false }: { admin?: boolean }) {
  const { id = '' } = useParams()
  const load = useCallback(async () => {
    const application = requireData<ApplicationDto | AdminApplicationDetailDto>(
      await (admin ? applicationApi.getApplicationDetail(id) : applicationApi.getApplication(id)))
    const docs = admin || application.status !== 'Draft' ? [] : requireData(await documentApi.getDocuments(id)).items
    const profile = !admin && application.status === 'Draft' ? requireData(await profileApi.getProfile()) : null
    return { application, docs, profile }
  }, [admin, id])
  const state = usePageData(load)
  const action = useAction()
  const [rejection, setRejection] = useState<{ id: string; reason: string } | null>(null)
  const app = state.data?.application
  const profile = state.data?.profile
  const [dirty, setDirty] = useState(false)

  if (app?.id !== id) return <Page title="Application"><Feedback {...state} /></Page>

  const reviewActions: ReviewApplicationRequest['action'][] = app.status === 'Submitted' || app.status === 'DocumentsRequested'
    ? ['UnderReview']
    : app.status === 'UnderReview' ? ['Approved', 'Rejected'] : []
  const editable = app.status === 'Draft'
  const review = admin && 'canReviewDocuments' in app ? app : null
  const pending = app.documents.some(doc => doc.verificationStatus === 'Pending')
  const busy = action.busy || state.loading

  function saveReview(request: () => Promise<unknown>, success: string) {
    if (busy) return
    void action.run(async () => {
      try {
        await request()
      } catch (error) {
        if (isAxiosError(error) && error.response?.status === 409) {
          setRejection(null)
          state.reload()
        }
        throw error
      }
      setRejection(null)
      state.reload()
    }, success)
  }

  return <Page title={app.productName}>
    <p>{app.referenceNumber} · {app.statusDisplay}</p>
    {review && <p>{review.customerFirstName} {review.customerLastName} · {review.customerEmail}</p>}
    {!admin && !editable && <p className="page-note">This application is read-only after submission.</p>}
    {app.adminRemarks && <p>{app.status === 'Rejected' && 'Rejection reason: '}{app.adminRemarks}</p>}
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    {!app.productDetails && <section className="panel">
      <h2>Original application details</h2>
      <p>Requested amount: ₹{app.requestedAmount.toLocaleString('en-IN')} · Purpose: {app.purpose || '—'}</p>
      <EmploymentSummary {...app} />
      {editable && <p>Confirm the correct product information below before submission.</p>}
    </section>}
    {editable && profile ? <form key={id + app.updatedAt} className="panel form-grid" onChange={() => setDirty(true)}
      onSubmit={event => {
        event.preventDefault()
        const form = event.currentTarget
        saveReview(async () => {
          await applicationApi.updateApplication(id, { productDetails: readProductFields(app.productCode, form) })
          setDirty(false)
        }, 'Draft saved. Request a new code after any changes.')
      }}>
      <h2>Application details</h2>
      {!profile.isComplete && <p><Link to="/profile">Complete your profile</Link> before submission.</p>}
      {['PLOAN-001', 'CC-001'].includes(app.productCode) && <EmploymentSummary {...profile} />}
      <ProductFields code={app.productCode} details={app.productDetails} employment={profile.employmentStatus} />
      <button disabled={busy || !dirty}>Save draft</button>
      {dirty && <p className="page-note">Save your changes before uploading documents or requesting a new code.</p>}
    </form> : app.productDetails && <section className="panel form-grid">
      <h2>Application details</h2>
      {app.employmentStatus && <EmploymentSummary {...app} occupation={app.productDetails.occupation} />}
      <ProductFields code={app.productCode} details={app.productDetails} employment={app.employmentStatus} readOnly />
    </section>}
    <section className="panel">
      <h2>Status history</h2>
      <ol className="records">{app.statusHistory.map(item => <li key={item.id}>
        <strong>{item.toStatusDisplay}</strong> · {new Date(item.changedAt).toLocaleString()}
        {item.remarks && <p>{item.remarks}</p>}
      </li>)}</ol>
    </section>
    {!admin && editable && <>
      {app.documents.length === 0 && <p className="page-note">
        Please upload the required documents before submitting your application.
      </p>}
      <DocumentUpload disabled={dirty || busy} applicationId={id} existingDocuments={state.data?.docs} onUploadComplete={state.reload} />
      <ApplicationSubmission key={id + app.updatedAt} applicationId={id} reload={state.reload}
        ready={!busy && !dirty && !!profile?.isComplete && !!app.productDetails && app.documents.length > 0} />
    </>}
    {(review || !editable) && <section className="panel">
      <h2>{!pending && app.documents.length > 0 ? 'Reviewed Documents' : review?.canReviewDocuments ? 'Review Documents' : 'Documents'}</h2>
      {app.documents.length === 0 && <p>No documents uploaded.</p>}
      <ul className="records">{app.documents.map(doc => <li key={doc.id}>
        <strong>{doc.fileName}</strong>
        <p>{doc.documentTypeDisplay} · {doc.verificationStatusDisplay}</p>
        {doc.verificationStatus === 'Rejected' && doc.verificationRemarks &&
          <p className="whitespace-pre-wrap">Rejection reason: {doc.verificationRemarks}</p>}
        {(doc.verifiedByUserEmail || doc.verifiedAt) && <p className="page-note">
          Reviewed{doc.verifiedByUserEmail && ' by ' + doc.verifiedByUserEmail}
          {doc.verifiedAt && ' · ' + new Date(doc.verifiedAt).toLocaleString()}
        </p>}
        <div className="actions">
          <button disabled={action.busy} onClick={() => void action.run(async () => {
            const blob = await documentApi.downloadDocument(id, doc.id)
            const url = URL.createObjectURL(blob)
            const link = document.createElement('a')
            link.href = url
            link.download = doc.fileName
            link.click()
            setTimeout(() => URL.revokeObjectURL(url), 1000)
          })}>Download</button>
          {review?.canReviewDocuments && doc.verificationStatus === 'Pending' && rejection?.id !== doc.id && <>
            <button disabled={busy} onClick={() => saveReview(
              () => documentApi.verifyDocument(doc.id, { verificationStatus: 'Verified' }), 'Document verified.')}>Verify</button>
            <button disabled={busy} onClick={() => setRejection({ id: doc.id, reason: '' })}>Reject Document</button>
          </>}
        </div>
        {review?.canReviewDocuments && doc.verificationStatus === 'Pending' && rejection?.id === doc.id &&
          <form className="form-grid mt-3" onSubmit={event => {
            event.preventDefault()
            const remarks = rejection.reason.trim()
            if (remarks) saveReview(() => documentApi.verifyDocument(doc.id, { verificationStatus: 'Rejected', remarks }), 'Document and application rejected.')
          }}>
            <p>Rejecting this document also rejects the application. This decision is final.</p>
            <label>Reason for rejecting {doc.fileName}
              <textarea required maxLength={1000} autoFocus disabled={busy} value={rejection.reason}
                onChange={event => setRejection({ id: doc.id, reason: event.target.value })} />
            </label>
            <div className="actions">
              <button disabled={busy || !rejection.reason.trim()}>Confirm rejection</button>
              <button type="button" disabled={busy} onClick={() => setRejection(null)}>Cancel</button>
            </div>
          </form>}
      </li>)}</ul>
    </section>}
    {review && reviewActions.length > 0 && <form key={app.status} className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const values = new FormData(event.currentTarget)
      saveReview(() => applicationApi.reviewApplication(id, {
        action: String(values.get('decision')) as ReviewApplicationRequest['action'],
        remarks: String(values.get('remarks')).trim() || undefined,
      }), 'Review saved.')
    }}>
      {app.status === 'UnderReview' && review.outstandingDocuments.length > 0 && <p className="page-note">
        Approval requires at least one document and verification of every upload.
      </p>}
      <label>Decision<select name="decision" required defaultValue={reviewActions.length === 1 ? 'UnderReview' : ''} disabled={busy}>
        {reviewActions.length > 1 && <option value="" disabled>Select a decision</option>}
        {reviewActions.map(value =>
        <option key={value} value={value} disabled={value === 'Approved' && review.outstandingDocuments.length > 0}>
          {({ UnderReview: 'Start Review', Approved: 'Approve', Rejected: 'Reject' })[value]}
        </option>)}</select></label>
      <label>Remarks (required for rejection)<textarea name="remarks" maxLength={2000} /></label>
      <button disabled={busy}>Save decision</button>
    </form>}
  </Page>
}

function ApplicationSubmission({ applicationId, reload, ready }: { applicationId: string; reload: () => void; ready: boolean }) {
  const [digits, setDigits] = useState(emptyOtp)
  const [delivery, setDelivery] = useState('')
  const countdown = useOtpCountdown()
  const action = useAction()

  return <section className="panel">
    <h2>Confirm application submission</h2>
    <p>Request a code sent to your account email. Your application becomes read-only after you submit it.</p>
    <Feedback error={action.error} message={action.message || delivery} />
    <form className="form-grid" onSubmit={event => {
      event.preventDefault()
      if (!ready || action.busy || digits.some(digit => !digit)) return
      void action.run(async () => {
        await applicationApi.submitApplication(applicationId, digits.join(''))
        reload()
      }, 'Application submitted.')
    }}>
      <button type="button" disabled={!ready || action.busy || countdown.seconds > 0} onClick={() => void action.run(async () => {
        const response = await applicationApi.requestSubmissionOtp(applicationId)
        setDelivery(response.message)
        setDigits(emptyOtp())
        countdown.start()
      })}>{countdown.seconds ? `Resend in ${countdown.seconds}s` : 'Send email code'}</button>
      <OtpInput digits={digits} onChange={setDigits} disabled={!ready || action.busy} />
      <button disabled={!ready || action.busy || digits.some(digit => !digit)}>Verify and submit</button>
    </form>
  </section>
}
