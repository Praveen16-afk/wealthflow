import { clsx } from 'clsx'

interface BadgeProps {
  children: React.ReactNode
  variant?: 'default' | 'success' | 'warning' | 'danger' | 'info' | 'neutral'
  size?: 'sm' | 'md'
  className?: string
}

const variantStyles = {
  default: 'bg-navy-100 text-navy-800',
  success: 'bg-green-100 text-green-800',
  warning: 'bg-amber-100 text-amber-800',
  danger: 'bg-red-100 text-red-800',
  info: 'bg-teal-100 text-teal-800',
  neutral: 'bg-gray-100 text-gray-800',
}

const sizeStyles = {
  sm: 'px-2 py-0.5 text-xs',
  md: 'px-2.5 py-1 text-sm',
}

export function Badge({ children, variant = 'default', size = 'md', className }: BadgeProps) {
  return (
    <span
      className={clsx(
        'inline-flex items-center font-medium rounded-full',
        variantStyles[variant],
        sizeStyles[size],
        className
      )}
    >
      {children}
    </span>
  )
}

export function StatusBadge({ status }: { status: string }) {
  const variants: Record<string, 'default' | 'success' | 'warning' | 'danger' | 'info' | 'neutral'> = {
    Draft: 'neutral',
    Submitted: 'info',
    UnderReview: 'warning',
    DocumentsRequested: 'warning',
    Approved: 'success',
    Rejected: 'danger',
    Open: 'info',
    InProgress: 'warning',
    Resolved: 'success',
    Closed: 'neutral',
    Pending: 'warning',
    Verified: 'success',
    Positive: 'success',
    Neutral: 'neutral',
    Negative: 'danger',
    Urgent: 'danger',
    Low: 'success',
    Medium: 'warning',
    High: 'danger',
    Critical: 'danger',
  }

  return <Badge variant={variants[status] || 'default'}>{status}</Badge>
}