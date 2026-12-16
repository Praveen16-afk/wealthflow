import { AlertCircle } from 'lucide-react'
import { clsx } from 'clsx'

interface ErrorMessageProps {
  message: string | string[]
  title?: string
  onDismiss?: () => void
  className?: string
}

export function ErrorMessage({ message, title = 'Error', onDismiss, className }: ErrorMessageProps) {
  const messages = Array.isArray(message) ? message : [message]

  return (
    <div
      className={clsx(
        'flex items-start gap-3 p-4 bg-danger-soft border border-danger/40 rounded-lg',
        className
      )}
      role="alert"
    >
      <AlertCircle className="h-5 w-5 text-danger flex-shrink-0 mt-0.5" aria-hidden="true" />
      <div className="flex-1">
        {title && <h4 className="font-medium text-danger mb-1">{title}</h4>}
        <ul className="text-danger text-sm space-y-1">
          {messages.map((msg, index) => (
            <li key={index} className="flex items-start gap-2">
              <span>•</span>
              <span>{msg}</span>
            </li>
          ))}
        </ul>
      </div>
      {onDismiss && (
        <button
          onClick={onDismiss}
          className="p-1 text-danger hover:text-danger hover:bg-danger-soft rounded transition-colors"
          aria-label="Dismiss error"
        >
          <svg className="h-5 w-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M6 18L18 6M6 6l12 12" />
          </svg>
        </button>
      )}
    </div>
  )
}

export function InlineError({ message }: { message: string }) {
  return (
    <p className="text-sm text-danger flex items-center gap-1.5" role="alert">
      <AlertCircle className="h-4 w-4 flex-shrink-0" aria-hidden="true" />
      {message}
    </p>
  )
}
