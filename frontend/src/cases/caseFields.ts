import type { CaseOutcome, CaseStatus, CaseType, DeviceCategory, FieldError, Role } from '../api/types'

export const caseEditorRoles: readonly Role[] = ['FrontDesk', 'Manager']

export const statusLabels: Record<CaseStatus, string> = {
  Received: 'Received',
  Diagnosing: 'Diagnosing',
  AwaitingParts: 'Awaiting parts',
  InRepair: 'In repair',
  ReadyForPickup: 'Ready for pickup',
  Closed: 'Closed',
}

export const outcomeLabels: Record<CaseOutcome, string> = {
  Repaired: 'Repaired',
  Replaced: 'Replaced',
  ReturnApproved: 'Return approved',
  RequestRejected: 'Request rejected',
}

export const caseTypeLabels: Record<CaseType, string> = {
  Repair: 'Repair',
  Warranty: 'Warranty',
  Return: 'Return',
}

export const deviceCategoryLabels: Record<DeviceCategory, string> = {
  Laptop: 'Laptop',
  Smartphone: 'Smartphone',
  Tablet: 'Tablet',
  Desktop: 'Desktop',
  Headphones: 'Headphones',
  Smartwatch: 'Smartwatch',
  Other: 'Other',
}

const dateOnly = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeZone: 'UTC' })
const dateTime = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

export function formatDate(value: string | null) {
  return value ? dateOnly.format(new Date(value)) : '—'
}

export function formatDateTime(value: string) {
  return dateTime.format(new Date(value))
}

export function casePath(id: string): `/cases/${string}` {
  return `/cases/${encodeURIComponent(id)}`
}

export function formText(form: FormData, name: string) {
  const value = form.get(name)
  return typeof value === 'string' ? value.trim() : ''
}

export function fieldMessage(details: FieldError[], field: string) {
  return details.filter((detail) => detail.field === field).map((detail) => detail.message).join(' ') || undefined
}
