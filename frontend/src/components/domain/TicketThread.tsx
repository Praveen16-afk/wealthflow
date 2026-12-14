import { useState } from 'react'
import { isAxiosError } from 'axios'
import { Send, Bot, User } from 'lucide-react'
import { clsx } from 'clsx'
import { TicketMessageDto } from '../../api/ticketApi'
import { ticketApi } from '../../api/ticketApi'
import { Button } from '../common/Button'
import { ErrorMessage } from '../common/ErrorMessage'

interface TicketThreadProps {
  ticketId: string
  messages: TicketMessageDto[]
  currentUserId: string
  readOnly: boolean
  onRefresh: () => void
}

export function TicketThread({ ticketId, messages, currentUserId, readOnly, onRefresh }: TicketThreadProps) {
  const [newMessage, setNewMessage] = useState('')
  const [sending, setSending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const handleSendMessage = async () => {
    if (readOnly || sending || !newMessage.trim()) return

    setSending(true)
    setError(null)

    try {
      const response = await ticketApi.addMessage(ticketId, { content: newMessage.trim() })
      if (response.success) {
        setNewMessage('')
        onRefresh()
      } else {
        setError(response.message || 'Failed to send message')
      }
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 409) {
        setError('The ticket changed. Your message was not sent.')
        onRefresh()
      } else {
        setError('Failed to send message. Please try again.')
      }
    } finally {
      setSending(false)
    }
  }

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault()
      handleSendMessage()
    }
  }

  return (
    <div className="bg-panel rounded-xl border border-line flex flex-col h-full">
      <div className="flex-1 overflow-y-auto p-5 space-y-6">
        {messages.length === 0 ? (
          <div className="text-center py-12 text-muted">
            <p>{readOnly ? 'No messages were sent.' : 'No messages yet. Start the conversation!'}</p>
          </div>
        ) : (
          messages.map((message) => (
            <div
              key={message.id}
              className={clsx(
                'flex gap-3',
                message.senderUserId === currentUserId ? 'flex-row-reverse' : 'flex-row'
              )}
            >
              <div
                className={clsx(
                  'flex-shrink-0 h-8 w-8 rounded-full flex items-center justify-center',
                  message.senderUserId === currentUserId ? 'bg-active' : 'bg-subtle'
                )}
              >
                {message.isAIDraft ? (
                  <Bot className="h-4 w-4 text-accent" />
                ) : (
                  <User className={clsx('h-4 w-4', message.senderUserId === currentUserId ? 'text-accent' : 'text-secondary')} />
                )}
              </div>
              <div
                className={clsx(
                  'max-w-[70%] min-w-0 rounded-2xl px-4 py-2',
                  message.senderUserId === currentUserId
                    ? 'bg-brand text-on-brand rounded-br-none'
                    : message.isAIDraft
                    ? 'bg-warning-soft text-ink border border-warning/40 rounded-br-none'
                    : 'bg-subtle text-ink rounded-bl-none'
                )}
              >
                <div className="flex items-center flex-wrap gap-2 mb-1">
                  <span className={clsx('text-xs font-medium', message.senderUserId === currentUserId ? 'text-on-brand' : 'text-muted')}>
                    {message.senderEmail}
                  </span>
                  {message.isAIDraft && (
                    <span className="text-xs bg-warning-soft text-warning px-1.5 py-0.5 rounded">AI Draft</span>
                  )}
                </div>
                <p className="whitespace-pre-wrap">{message.content}</p>
                <p className={clsx('text-xs mt-1', message.senderUserId === currentUserId ? 'text-on-brand' : 'text-muted')}>
                  {new Date(message.sentAt).toLocaleString()}
                </p>
              </div>
            </div>
          ))
        )}
      </div>
      {error && <ErrorMessage message={error} onDismiss={() => setError(null)} className="mb-3" />}
      {!readOnly && <div className="border-t border-line p-4">
        <div className="flex gap-2">
          <textarea
            value={newMessage}
            onChange={(e) => setNewMessage(e.target.value)}
            onKeyDown={handleKeyDown}
            placeholder="Type your message... (Shift+Enter for new line)"
            className="ticket-composer flex-1 px-4 py-2.5 border border-field-line rounded-lg focus:outline-none focus:ring-2 focus:ring-focus focus:border-transparent resize-none min-h-[48px] max-h-32"
            disabled={sending}
            rows={1}
          />
          <Button onClick={handleSendMessage} loading={sending} disabled={!newMessage.trim() || sending}>
            <Send className="h-4 w-4" />
          </Button>
        </div>
      </div>}
    </div>
  )
}

