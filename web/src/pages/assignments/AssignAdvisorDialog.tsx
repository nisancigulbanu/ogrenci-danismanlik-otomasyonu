import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { advisorAssignmentsApi } from '../../api/advisorAssignments'
import { ApiError } from '../../api/client'
import type { AdvisorListItem, AssignAdvisorResult } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { TextArea } from '../../components/TextArea'
import { advisorFullName } from '../../lib/format'
import styles from './AssignAdvisorDialog.module.css'

// Sunucudaki AdvisorAssignmentRules ile aynı sınır (asıl kontrol sunucudadır)
const NOTE_MAX = 500
const LISTED_NAMES = 5

/** Atama penceresine gelen seçili öğrenci. */
export interface SelectedStudent {
  id: number
  name: string
  studentNumber: string
  currentAdvisorId: number | null
}

/**
 * Seçilen öğrencileri bir danışmana atama penceresi (Senaryo 5, adım 3–4). Danışman seçeneklerinde mevcut öğrenci sayısı
 * gösterilir. Başka danışmanı olan öğrencilerin ataması kapatılır (silinmez, geçmişte kalır).
 */
export function AssignAdvisorDialog({
  students,
  advisors,
  onClose,
  onAssigned,
}: {
  students: SelectedStudent[]
  advisors: AdvisorListItem[]
  onClose: () => void
  onAssigned: (result: AssignAdvisorResult, advisor: AdvisorListItem) => void
}) {
  const queryClient = useQueryClient()
  const [advisorId, setAdvisorId] = useState('')
  const [note, setNote] = useState('')
  const [advisorError, setAdvisorError] = useState<string>()

  const activeAdvisors = advisors.filter((a) => a.isActive)
  const selectedAdvisor = activeAdvisors.find((a) => String(a.id) === advisorId)
  const reassigned = selectedAdvisor
    ? students.filter((s) => s.currentAdvisorId !== null && s.currentAdvisorId !== selectedAdvisor.id).length
    : 0

  const mutation = useMutation({
    mutationFn: (advisor: AdvisorListItem) =>
      advisorAssignmentsApi.assign({ studentIds: students.map((s) => s.id), advisorId: advisor.id, note: note.trim() || null }),
    onSuccess: async (result, advisor) => {
      // Atama listesi, danışman öğrenci sayıları ve bölüm öğrenci listesindeki danışman sütunu yenilensin
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['advisor-assignments'] }),
        queryClient.invalidateQueries({ queryKey: ['advisors'] }),
        queryClient.invalidateQueries({ queryKey: ['students'] }),
      ])
      onAssigned(result, advisor)
    },
  })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (!selectedAdvisor) {
      setAdvisorError('Bir danışman seçin.')
      return
    }
    setAdvisorError(undefined)
    mutation.mutate(selectedAdvisor)
  }

  const listed = students.slice(0, LISTED_NAMES)
  const advisorOptions = [
    { value: '', label: 'Danışman seçin' },
    ...activeAdvisors.map((a) => ({ value: String(a.id), label: `${advisorFullName(a)} — ${a.activeStudentCount} öğrenci` })),
  ]

  return (
    <Dialog title="Danışmana ata" onClose={onClose} size="small" closeOnBackdrop={false}>
      <form className={styles.form} onSubmit={submit} noValidate>
        {mutation.isError ? (
          <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Atama yapılamadı. Lütfen tekrar deneyin.'}</Alert>
        ) : null}

        <div>
          <p className={styles.label}>Seçilen öğrenciler ({students.length})</p>
          <ul className={styles.students}>
            {listed.map((s) => (
              <li key={s.id}>
                {s.name} <span className={styles.muted}>{s.studentNumber}</span>
              </li>
            ))}
            {students.length > LISTED_NAMES ? (
              <li className={styles.muted}>ve {students.length - LISTED_NAMES} öğrenci daha</li>
            ) : null}
          </ul>
        </div>

        <div>
          <Select
            label="Danışman"
            options={advisorOptions}
            value={advisorId}
            onChange={(e) => setAdvisorId(e.target.value)}
            aria-invalid={advisorError ? true : undefined}
            aria-describedby={advisorError ? 'assign-advisor-error' : undefined}
          />
          {advisorError ? (
            <p id="assign-advisor-error" className={styles.error}>
              {advisorError}
            </p>
          ) : null}
        </div>

        {reassigned > 0 ? (
          <Alert variant="info">
            {reassigned} öğrencinin mevcut ataması kapatılacak. Eski atama geçmişte korunur; görüşme notları yeni danışmana görünür.
          </Alert>
        ) : null}

        <TextArea
          label="Not"
          hint="İsteğe bağlı; örneğin değişikliğin nedeni. Yalnızca bölüm yetkilileri görür."
          rows={3}
          maxLength={NOTE_MAX}
          value={note}
          onChange={(e) => setNote(e.target.value)}
        />

        <div className={styles.actions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            Ata
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
