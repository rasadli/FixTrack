import { lazy, Suspense, useCallback, useState } from 'react'
import type { ReactNode } from 'react'
import { FeedbackContext } from './FeedbackContext'
import type { FeedbackSeverity } from './FeedbackContext'

const FeedbackSnackbar = lazy(() => import('./FeedbackSnackbar'))

interface Notice {
  id: number
  message: string
  severity: FeedbackSeverity
}

export function FeedbackProvider({ children }: { children: ReactNode }) {
  const [notice, setNotice] = useState<Notice>()
  const notify = useCallback((message: string, severity: FeedbackSeverity = 'success') => {
    setNotice((previous) => ({ id: (previous?.id ?? 0) + 1, message, severity }))
  }, [])

  return (
    <FeedbackContext.Provider value={notify}>
      {children}
      {notice && (
        <Suspense fallback={null}>
          <FeedbackSnackbar key={notice.id} message={notice.message} severity={notice.severity} />
        </Suspense>
      )}
    </FeedbackContext.Provider>
  )
}
