import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Alert, Box, Button, Paper, Stack, TextField, Typography } from '@mui/material'
import type { EvidenceResponse, Role } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { useFeedback } from '../feedback/FeedbackContext'
import { casePath, formatDateTime } from './caseFields'
import { QueryFeedback } from './CaseUi'
import { useApiQuery } from './useApiQuery'
import { useCaseMutation } from './useCaseMutation'

const maxFileBytes = 5 * 1024 * 1024
const acceptedTypes = 'image/jpeg,image/png,application/pdf'

function formatSize(bytes: number) {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

/** Loads one evidence file with the user's token and gives back a local object URL for it. */
function useEvidenceUrl(path: `/${string}`, load: boolean) {
  const { request } = useAuth()
  const [url, setUrl] = useState<string>()

  useEffect(() => {
    if (!load) return
    const controller = new AbortController()
    let objectUrl: string | undefined
    request.download(path, controller.signal)
      .then((blob) => {
        if (controller.signal.aborted) return
        objectUrl = URL.createObjectURL(blob)
        setUrl(objectUrl)
      })
      .catch(() => undefined)
    return () => {
      controller.abort()
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [request, path, load])

  return url
}

function EvidenceItem({ caseId, item, canDelete, onDeleted }: {
  caseId: string
  item: EvidenceResponse
  canDelete: boolean
  onDeleted: (message: string) => void
}) {
  const { request } = useAuth()
  const notify = useFeedback()
  const mutation = useCaseMutation({ toastRequestErrors: true })
  const isImage = item.contentType.startsWith('image/')
  const filePath = `${casePath(caseId)}/evidence/${item.id}/file` as const
  const thumbnail = useEvidenceUrl(filePath, isImage)

  async function open() {
    try {
      const blob = await request.download(filePath)
      const url = URL.createObjectURL(blob)
      window.open(url, '_blank', 'noopener')
      setTimeout(() => URL.revokeObjectURL(url), 60_000)
    } catch {
      notify('Could not open the file.', 'error')
    }
  }

  async function remove() {
    const result = await mutation.submit<null>(`${casePath(caseId)}/evidence/${item.id}`, 'DELETE')
    if (result) onDeleted(result.message)
  }

  return (
    <Box component="li" sx={{ display: 'flex', gap: 2, alignItems: 'center', '&:not(:last-child)': { mb: 2 } }}>
      <Box sx={{
        width: 72, height: 72, flexShrink: 0, borderRadius: 1, border: 1, borderColor: 'divider',
        display: 'grid', placeItems: 'center', overflow: 'hidden', bgcolor: 'action.hover',
      }}>
        {isImage && thumbnail
          ? <Box component="img" src={thumbnail} alt={item.note ?? item.fileName} sx={{ width: '100%', height: '100%', objectFit: 'cover' }} />
          : <Typography variant="caption" fontWeight={700} color="text.secondary">{isImage ? '…' : 'PDF'}</Typography>}
      </Box>
      <Box sx={{ minWidth: 0, flexGrow: 1 }}>
        <Typography fontWeight={700} sx={{ overflowWrap: 'anywhere' }}>{item.fileName}</Typography>
        {item.note && <Typography sx={{ overflowWrap: 'anywhere' }}>{item.note}</Typography>}
        <Typography variant="body2" color="text.secondary">
          {item.uploadedBy.name} · <time dateTime={item.uploadedAt}>{formatDateTime(item.uploadedAt)}</time> · {formatSize(item.sizeBytes)}
        </Typography>
      </Box>
      <Stack direction="row" gap={0.5}>
        <Button size="small" onClick={open}>Open</Button>
        {canDelete && <Button size="small" color="error" disabled={mutation.pending} onClick={remove}>Delete</Button>}
      </Stack>
    </Box>
  )
}

export function CaseEvidenceSection({ caseId, role, open }: { caseId: string; role?: Role; open: boolean }) {
  const notify = useFeedback()
  const { result, loading, error, retry } = useApiQuery<EvidenceResponse[]>(`${casePath(caseId)}/evidence`)
  const upload = useCaseMutation()
  const fileInput = useRef<HTMLInputElement>(null)
  const [file, setFile] = useState<File>()
  const [note, setNote] = useState('')
  const [fileError, setFileError] = useState<string>()

  const items = Array.isArray(result?.data) ? result.data : []
  const serverFileError = upload.problem?.details.find((detail) => detail.field === 'file')?.message
  const noteError = upload.problem?.details.find((detail) => detail.field === 'note')?.message

  function choose(selected: File | undefined) {
    setFile(selected)
    setFileError(selected && selected.size > maxFileBytes ? 'The file must be at most 5 MB.' : undefined)
    upload.setProblem(undefined)
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (!file) {
      setFileError('Choose a photo or PDF.')
      return
    }
    if (fileError) return

    const form = new FormData()
    form.append('file', file)
    if (note.trim()) form.append('note', note.trim())

    const saved = await upload.submit<EvidenceResponse>(`${casePath(caseId)}/evidence`, 'POST', form)
    if (saved) {
      notify(saved.message)
      setFile(undefined)
      setNote('')
      if (fileInput.current) fileInput.current.value = ''
      retry()
    }
  }

  function deleted(message: string) {
    notify(message)
    retry()
  }

  return (
    <Paper component="section" variant="outlined" sx={{ p: 2.5 }} aria-labelledby="evidence-heading">
      <Typography id="evidence-heading" component="h2" variant="h6">Evidence</Typography>
      <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
        Photos and documents for this case, such as the device's condition at intake, damaged parts or a warranty receipt.
        Staff only; customers do not see them.
      </Typography>

      <QueryFeedback loading={loading} error={error} retry={retry} loadingLabel="Loading evidence" />
      {result && items.length === 0 && <Typography sx={{ mt: 2 }}>No evidence yet.</Typography>}
      {items.length > 0 && (
        <Box component="ul" sx={{ listStyle: 'none', m: 0, mt: 2, p: 0 }}>
          {items.map((item) => (
            <EvidenceItem key={item.id} caseId={caseId} item={item} canDelete={role === 'Manager'} onDeleted={deleted} />
          ))}
        </Box>
      )}

      {open && role && (
        <Box component="form" onSubmit={submit} noValidate sx={{ mt: 2.5 }}>
          <Stack direction={{ xs: 'column', sm: 'row' }} gap={1.5} alignItems={{ xs: 'stretch', sm: 'flex-start' }}>
            <Box>
              <Button component="label" variant="outlined" disabled={upload.pending}>
                {file ? 'Change file' : 'Choose file'}
                <input
                  ref={fileInput}
                  hidden
                  type="file"
                  accept={acceptedTypes}
                  aria-label="Evidence file"
                  onChange={(event) => choose(event.target.files?.[0])}
                />
              </Button>
              <Typography variant="body2" color={fileError || serverFileError ? 'error' : 'text.secondary'} sx={{ mt: 0.5 }}>
                {fileError ?? serverFileError ?? (file ? file.name : 'JPEG, PNG or PDF, up to 5 MB')}
              </Typography>
            </Box>
            <TextField
              label="Note (optional)"
              size="small"
              value={note}
              onChange={(event) => setNote(event.target.value)}
              error={Boolean(noteError)}
              helperText={noteError}
              slotProps={{ htmlInput: { maxLength: 500 } }}
              sx={{ flexGrow: 1 }}
            />
            <Button type="submit" variant="contained" disabled={upload.pending}>Upload</Button>
          </Stack>
          {upload.problem && upload.problem.details.length === 0 && (
            <Alert severity="error" sx={{ mt: 1.5 }}>{upload.problem.message}</Alert>
          )}
        </Box>
      )}
    </Paper>
  )
}
