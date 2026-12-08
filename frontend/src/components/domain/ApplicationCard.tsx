import { NavLink } from 'react-router-dom'
import { ArrowRight, Clock, DollarSign, AlertCircle } from 'lucide-react'
import { clsx } from 'clsx'
import { ApplicationListDto, ApplicationStatus } from '../../api/applicationApi'
import { Badge } from '../common/Badge'

interface ApplicationCardProps {
  application: ApplicationListDto
  onClick?: () => void
}

const statusIcons = {
  Draft: Clock,
  Submitted: ArrowRight,
  UnderReview: AlertCircle,
  DocumentsRequested: AlertCircle,
  Approved: DollarSign,
  Rejected: AlertCircle,
}

const statusColors: Record<ApplicationStatus, 'default' | 'success' | 'warning' | 'danger' | 'info' | 'neutral'> = {
  Draft: 'neutral',
  Submitted: 'info',
  UnderReview: 'warning',
  DocumentsRequested: 'warning',
  Approved: 'success',
  Rejected: 'danger',
}

export function ApplicationCard({ application, onClick }: ApplicationCardProps) {
  const StatusIcon = statusIcons[application.status]
  const statusVariant = statusColors[application.status]

  const formatCurrency = (amount: number) => {
    return new Intl.NumberFormat('en-IN', {
      style: 'currency',
      currency: 'INR',
      minimumFractionDigits: 0,
      maximumFractionDigits: 0,
    }).format(amount)
  }

  return (
    <div className="bg-panel rounded-xl border border-line hover:border-accent hover:shadow-panel transition-all duration-200 p-5">
      <div className="flex items-start justify-between gap-4">
        <div className="flex-1 min-w-0">
          <div className="flex items-center gap-2 mb-2">
            <NavLink to={`/applications/${application.id}`} onClick={onClick} className="font-semibold text-ink hover:text-accent transition-colors">
              {application.referenceNumber}
            </NavLink>
            <Badge variant={statusVariant}>{application.statusDisplay}</Badge>
          </div>
          <p className="text-sm text-secondary mb-3 truncate">{application.productName}</p>
          <div className="flex items-center gap-4 text-sm text-muted">
            <span className="flex items-center gap-1">
              <DollarSign className="h-4 w-4" />
              {formatCurrency(application.requestedAmount)}
            </span>
            {application.submittedAt && (
              <span className="flex items-center gap-1">
                <Clock className="h-4 w-4" />
                Submitted {new Date(application.submittedAt).toLocaleDateString()}
              </span>
            )}
          </div>
        </div>
        <div className="flex-shrink-0">
          <NavLink
            to={`/applications/${application.id}`}
            onClick={onClick}
            className="p-2 rounded-lg text-muted hover:text-accent hover:bg-active transition-colors"
            aria-label="View application details"
          >
            <ArrowRight className="h-5 w-5" />
          </NavLink>
        </div>
      </div>
    </div>
  )
}
