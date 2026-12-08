import { TableHTMLAttributes, forwardRef } from 'react'
import { clsx } from 'clsx'

interface Column<T> {
  key: string
  header: string
  render?: (row: T) => React.ReactNode
  className?: string
}

interface TableProps<T> extends TableHTMLAttributes<HTMLTableElement> {
  columns: Column<T>[]
  data: T[]
  keyExtractor: (row: T) => string
  emptyMessage?: string
  striped?: boolean
  hoverable?: boolean
}

export function Table<T>({
  columns,
  data,
  keyExtractor,
  emptyMessage = 'No data available',
  striped = true,
  hoverable = true,
  className,
  children,
  ...props
}: TableProps<T>) {
  return (
    <div className="overflow-x-auto rounded-lg border border-line bg-panel">
      <table className={clsx('w-full', className)} {...props}>
        <thead className="bg-hover border-b border-line">
          <tr>
            {columns.map((column) => (
              <th
                key={column.key}
                className={clsx(
                  'px-4 py-3 text-left text-xs font-semibold text-secondary uppercase tracking-wider',
                  column.className
                )}
              >
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-line">
          {data.length === 0 ? (
            <tr>
              <td colSpan={columns.length} className="px-4 py-12 text-center text-muted">
                {emptyMessage}
              </td>
            </tr>
          ) : (
            data.map((row) => (
              <tr
                key={keyExtractor(row)}
                className={clsx(
                  hoverable && 'hover:bg-hover transition-colors',
                  striped && 'even:bg-panel odd:bg-hover/30'
                )}
              >
                {columns.map((column) => (
                  <td key={column.key} className={clsx('px-4 py-3 text-sm text-ink', column.className)}>
                    {column.render ? column.render(row) : (row as Record<string, unknown>)[column.key]?.toString() ?? '-'}
                  </td>
                ))}
              </tr>
            ))
          )}
        </tbody>
      </table>
    </div>
  )
}
