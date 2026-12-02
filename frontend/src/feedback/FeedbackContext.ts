import { createContext, useContext } from 'react'

export type FeedbackSeverity = 'success' | 'error'
type Notify = (message: string, severity?: FeedbackSeverity) => void

export const FeedbackContext = createContext<Notify | null>(null)

export function useFeedback() {
  const notify = useContext(FeedbackContext)
  if (!notify) throw new Error('useFeedback requires a FeedbackProvider.')
  return notify
}
