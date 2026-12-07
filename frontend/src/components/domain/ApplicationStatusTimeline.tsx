import { CheckCircle, Clock, AlertCircle, XCircle, UserCircle } from 'lucide-react'
import { clsx } from 'clsx'
import { ApplicationStatusHistoryDto, ApplicationStatus } from '../../api/applicationApi'

interface ApplicationStatusTimelineProps {
  history: ApplicationStatusHistoryDto[]
  currentStatus: ApplicationStatus
}

const statusConfig: Record<ApplicationStatus, { label: string; icon: React.ComponentType<{ className?: string }>; color: string }> = {
  Draft: { label: 'Draft', icon: Clock, color: 'text-gray-400' },
  Submitted: { label: 'Submitted', icon: ArrowRight, color: 'text-teal-500' },
  UnderReview: { label: 'Under Review', icon: AlertCircle, color: 'text-amber-500' },
  DocumentsRequested: { label: 'Documents Requested', icon: AlertCircle, color: 'text-amber-500' },
  Approved: { label: 'Approved', icon: CheckCircle, color: 'text-green-500' },
  Rejected: { label: 'Rejected', icon: XCircle, color: 'text-red-500' },
}

import { ArrowRight } from 'lucide-react'

export function ApplicationStatusTimeline({ history, currentStatus }: ApplicationStatusTimelineProps) {
  const statusOrder: ApplicationStatus[] = ['Draft', 'Submitted', 'UnderReview', 'DocumentsRequested', 'Approved', 'Rejected']
  
  const completedStatuses = history
    .filter(h => h.toStatus !== 'Draft')
    .map(h => h.toStatus)
  
  const uniqueCompleted = [...new Set(completedStatuses)]
  
  const allStatuses = statusOrder.filter(s => 
    uniqueCompleted.includes(s) || s === currentStatus || s === 'Draft'
  )

  return (
    <div className="bg-white rounded-xl border border-gray-200 p-5">
      <h3 className="text-lg font-semibold text-navy-900 mb-5">Application Timeline</h3>
      <div className="relative">
        <div className="absolute left-6 top-0 bottom-0 w-0.5 bg-gray-200" aria-hidden="true" />
        <div className="space-y-6">
          {allStatuses.map((status, index) => {
            const config = statusConfig[status]
            const isCompleted = uniqueCompleted.includes(status)
            const isCurrent = status === currentStatus && !['Approved', 'Rejected'].includes(currentStatus)
            const isLast = index === allStatuses.length - 1

            const historyEntry = history.find(h => h.toStatus === status)
            const isDraft = status === 'Draft'

            return (
              <div key={status} className="relative flex gap-4">
                <div className={clsx('flex-shrink-0 flex items-center justify-center h-10 w-10 rounded-full border-2 transition-all', 
                  isCompleted || isCurrent 
                    ? `bg-${config.color.replace('text-', '')} border-${config.color.replace('text-', '')} text-white`
                    : 'bg-white border-gray-300 text-gray-400'
                )}>
                  {isCompleted && <CheckCircle className="h-5 w-5" />}
                  {isCurrent && !isCompleted && <Clock className="h-5 w-5 animate-pulse" />}
                  {!isCompleted && !isCurrent && <config.icon className={`h-5 w-5 ${config.color}`} />}
                </div>
                <div className="flex-1 pt-1 pb-4">
                  <div className="flex items-center gap-2">
                    <span className={clsx('font-medium text-sm', 
                      isCompleted || isCurrent ? 'text-navy-900' : 'text-gray-500'
                    )}>
                      {config.label}
                    </span>
                    {isCurrent && !isCompleted && (
                      <span className="text-xs bg-amber-100 text-amber-800 px-2 py-0.5 rounded-full">
                        Current
                      </span>
                    )}
                  </div>
                  {historyEntry && (
                    <div className="mt-1 text-sm text-gray-500 space-y-1">
                      <p>By: {historyEntry.changedByUserEmail}</p>
                      <p>{new Date(historyEntry.changedAt).toLocaleString()}</p>
                      {historyEntry.remarks && (
                        <p className="italic">"{historyEntry.remarks}"</p>
                      )}
                    </div>
                  )}
                  {isDraft && !historyEntry && (
                    <p className="mt-1 text-sm text-gray-500">Application created</p>
                  )}
                </div>
              </div>
            )
          })}
        </div>
      </div>
    </div>
  )
}