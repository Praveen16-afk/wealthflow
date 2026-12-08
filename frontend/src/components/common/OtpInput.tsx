import { useEffect, useRef, useState } from 'react'

export function OtpInput({ digits, onChange, disabled }: {
  digits: string[]
  onChange: (digits: string[]) => void
  disabled?: boolean
}) {
  const inputs = useRef<Array<HTMLInputElement | null>>([])

  function insert(index: number, text: string) {
    const incoming = text.replace(/[^0-9]/g, '').slice(0, 6)
    const next = [...digits]
    const start = incoming.length === 6 ? 0 : index
    if (!incoming) next[index] = ''
    else incoming.split('').slice(0, 6 - start).forEach((digit, offset) => {
      next[start + offset] = digit
    })
    onChange(next)
    if (incoming) inputs.current[Math.min(start + incoming.length, 5)]?.focus()
  }

  return <fieldset>
    <legend className="mb-2 font-medium">Six-digit email code</legend>
    <div className="flex max-w-80 gap-2">
      {digits.map((digit, index) => <input
        key={index}
        ref={element => { inputs.current[index] = element }}
        aria-label={`Code digit ${index + 1} of 6`}
        autoComplete={index === 0 ? 'one-time-code' : 'off'}
        inputMode="numeric"
        value={digit}
        className="text-center"
        disabled={disabled}
        onFocus={event => event.currentTarget.select()}
        onChange={event => insert(index, event.target.value)}
        onPaste={event => {
          event.preventDefault()
          insert(index, event.clipboardData.getData('text'))
        }}
        onKeyDown={event => {
          if (event.key === 'Backspace' && !digit && index > 0) {
            event.preventDefault()
            const next = [...digits]
            next[index - 1] = ''
            onChange(next)
            inputs.current[index - 1]?.focus()
          }
          if (event.key === 'ArrowLeft' && index > 0) inputs.current[index - 1]?.focus()
          if (event.key === 'ArrowRight' && index < 5) inputs.current[index + 1]?.focus()
        }}
      />)}
    </div>
  </fieldset>
}

export function useOtpCountdown(initialDeadline = 0) {
  const [deadline, setDeadline] = useState(initialDeadline)
  const [now, setNow] = useState(Date.now)
  const seconds = Math.max(0, Math.ceil((deadline - now) / 1000))

  useEffect(() => {
    if (!deadline || deadline <= Date.now()) return
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [deadline, seconds === 0])

  return {
    seconds,
    start: () => {
      const current = Date.now()
      setNow(current)
      setDeadline(current + 60_000)
    },
  }
}

export const emptyOtp = () => Array<string>(6).fill('')
