import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { authApi } from '../api/authApi'
import { emptyOtp, OtpInput, useOtpCountdown } from '../components/common/OtpInput'
import { Feedback, Page } from './Page'
import { useAction } from './pageState'

export const pendingEmailKey = 'wealthflow.pendingEmailVerification'

interface PendingEmail {
  challengeId: string
  sentAt?: number
  message?: string
}

function readPending(): PendingEmail | null {
  try {
    const value = JSON.parse(sessionStorage.getItem(pendingEmailKey) || 'null')
    return typeof value?.challengeId === 'string' ? value : null
  } catch {
    return null
  }
}

export function VerifyEmailPage() {
  const navigate = useNavigate()
  const [pending] = useState(readPending)
  const [digits, setDigits] = useState(emptyOtp)
  const countdown = useOtpCountdown(pending?.sentAt ? pending.sentAt + 60_000 : 0)
  const action = useAction()

  return <main className="public-page">
    <Page publicHeader title="Verify your email">
      {!pending ? <p>Sign in with your registration details to resume verification.</p> : <>
        <p>Enter the code from your email. It expires after five minutes.</p>
        <Feedback error={action.error} message={action.message || pending.message} />
        <form className="panel form-grid" onSubmit={event => {
          event.preventDefault()
          if (digits.some(digit => !digit)) return
          void action.run(async () => {
            await authApi.verifyEmail(pending.challengeId, digits.join(''))
            sessionStorage.removeItem(pendingEmailKey)
            navigate('/login', { replace: true, state: { emailVerified: true } })
          })
        }}>
          <OtpInput digits={digits} onChange={setDigits} disabled={action.busy} />
          <button disabled={action.busy || digits.some(digit => !digit)}>Verify email</button>
          <button type="button" disabled={action.busy || countdown.seconds > 0} onClick={() => void action.run(async () => {
            const response = await authApi.resendOtp(pending.challengeId)
            const sentAt = Date.now()
            sessionStorage.setItem(pendingEmailKey, JSON.stringify({ ...pending, sentAt, message: response.message }))
            setDigits(emptyOtp())
            countdown.start()
          }, 'If the verification request is active, check your inbox for a new code.')}>
            {countdown.seconds ? `Resend in ${countdown.seconds}s` : 'Resend code'}
          </button>
        </form>
      </>}
      <Link to="/login">Back to sign in</Link>
    </Page>
  </main>
}
