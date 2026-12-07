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
        'flex items-start gap-3 p-4 bg-red-50 border border-red-200 rounded-lg',
        className
      )}
      role="alert"
    >
      <AlertCircle className="h-5 w-5 text-red-500 flex-shrink-0 mt-0.5" aria-hidden="true" />
      <div className="flex-1">
        {title && <h4 className="font-medium text-red-800 mb-1">{title}</h4>}
        <ul className="text-red-700 text-sm space-y-1">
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
          className="p-1 text-red-500 hover:text-red-700 hover:bg-red-100 rounded transition-colors"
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
    <p className="text-sm text-red-600 flex items-center gap-1.5" role="alert">
      <AlertCircle className="h-4 w-4 flex-shrink-0" aria-hidden="true" />
      {message}
    </p>
  )
}