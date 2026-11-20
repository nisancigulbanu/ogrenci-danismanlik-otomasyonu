import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { alertsApi } from '../../api/alerts'
import { ApiError } from '../../api/client'
import { meetingNotesApi } from '../../api/meetingNotes'
import type { MeetingNote, MeetingNoteRequest, MeetingTopic, MeetingType } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Checkbox } from '../../components/Checkbox'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { describeAlert } from '../../lib/alerts'
import { meetingTopicLabels, meetingTypeLabels, todayIsoDate } from '../../lib/format'
import styles from './MeetingNoteDialog.module.css'

// Sunucudaki MeetingNoteRules ile aynı sınırlar (asıl kontrol sunucudadır)
const SUMMARY_MAX = 4000
const DECISION_MAX = 2000
const NEXT_STEP_MAX = 1000

interface FormState {
  meetingDate: string
  meetingType: MeetingType
  topic: MeetingTopic
  summary: string
  decision: string
  nextStep: string
  isSharedWithStudent: boolean
  requiresFollowUp: boolean
  nextMeetingDate: string
  /** Bu görüşmede ele alınan uyarılar ("görüşüldü" olarak bu nota bağlanır) */
  discussedAlertIds: number[]
}

type FieldErrors = Partial<Record<'meetingDate' | 'summary' | 'nextMeetingDate', string>>

/** Yeni not için ön doldurulan alanlar (ör. tamamlanan randevudan: tarih, tür, konu). */
export type MeetingNoteInitialValues = Partial<Pick<FormState, 'meetingDate' | 'meetingType' | 'topic'>>

function initialState(note?: MeetingNote, initialValues?: MeetingNoteInitialValues): FormState {
  return {
    meetingDate: note?.meetingDate ?? initialValues?.meetingDate ?? todayIsoDate(),
    meetingType: note?.meetingType ?? initialValues?.meetingType ?? 'InPerson',
    topic: note?.topic ?? initialValues?.topic ?? 'AcademicStatus',
    summary: note?.summary ?? '',
    decision: note?.decision ?? '',
    nextStep: note?.nextStep ?? '',
    isSharedWithStudent: note?.isSharedWithStudent ?? false,
    requiresFollowUp: note?.requiresFollowUp ?? false,
    nextMeetingDate: note?.nextMeetingDate ?? '',
    discussedAlertIds: note?.discussedAlertIds ?? [],
  }
}

/** İstemci tarafı ön kontrol: kullanıcıya hızlı geri bildirim için. Aynı kurallar sunucuda da uygulanır. */
function validateMeetingNote(form: FormState, today: string, originalDate?: string): FieldErrors {
  const errors: FieldErrors = {}
  if (!form.meetingDate) {
    errors.meetingDate = 'Görüşme tarihini girin.'
  } else if (form.meetingDate !== originalDate && form.meetingDate > today) {
    errors.meetingDate = 'Görüşme tarihi ileri bir tarih olamaz.'
  }
  if (!form.summary.trim()) {
    errors.summary = 'Görüşme özetini yazın.'
  }
  if (form.requiresFollowUp && form.nextMeetingDate && form.meetingDate && form.nextMeetingDate <= form.meetingDate) {
    errors.nextMeetingDate = 'Sonraki görüşme tarihi, görüşme tarihinden sonra olmalıdır.'
  }
  return errors
}

function toRequest(form: FormState): MeetingNoteRequest {
  return {
    meetingDate: form.meetingDate,
    meetingType: form.meetingType,
    topic: form.topic,
    summary: form.summary.trim(),
    decision: form.decision.trim() || null,
    nextStep: form.nextStep.trim() || null,
    isSharedWithStudent: form.isSharedWithStudent,
    requiresFollowUp: form.requiresFollowUp,
    nextMeetingDate: form.requiresFollowUp && form.nextMeetingDate ? form.nextMeetingDate : null,
    discussedAlertIds: form.discussedAlertIds,
  }
}

const typeOptions = Object.entries(meetingTypeLabels).map(([value, label]) => ({ value, label }))
const topicOptions = Object.entries(meetingTopicLabels).map(([value, label]) => ({ value, label }))

/** Görüşme notu ekleme/düzenleme penceresi (rapor Senaryo 2, adım 3–5). note verilirse düzenleme yapılır. */
export function MeetingNoteDialog({
  studentId,
  note,
  initialValues,
  onClose,
}: {
  studentId: number
  note?: MeetingNote
  initialValues?: MeetingNoteInitialValues
  onClose: () => void
}) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<FormState>(() => initialState(note, initialValues))
  const [errors, setErrors] = useState<FieldErrors>({})
  const today = todayIsoDate()

  // Seçilebilir uyarılar: henüz görüşülmemiş olanlar + (düzenlemede) bu notta zaten işaretlenmiş olanlar
  const alertsQuery = useQuery({ queryKey: ['alerts', studentId], queryFn: () => alertsApi.forStudent(studentId) })
  const linkedAlertIds = new Set(note?.discussedAlertIds ?? [])
  const selectableAlerts = (alertsQuery.data?.items ?? []).filter((a) => a.discussedAt === null || linkedAlertIds.has(a.id))

  const mutation = useMutation({
    mutationFn: (request: MeetingNoteRequest) =>
      note ? meetingNotesApi.update(note.id, request) : meetingNotesApi.create(studentId, request),
    onSuccess: async () => {
      // Zaman çizelgesi ve listedeki "son görüşme" sütunu yenilensin
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['meeting-notes', studentId] }),
        queryClient.invalidateQueries({ queryKey: ['students'] }),
        queryClient.invalidateQueries({ queryKey: ['alerts', studentId] }),
      ])
      onClose()
    },
  })

  const update = <K extends keyof FormState>(key: K, value: FormState[K]) => setForm((current) => ({ ...current, [key]: value }))

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const found = validateMeetingNote(form, today, note?.meetingDate)
    setErrors(found)
    if (Object.keys(found).length === 0) {
      mutation.mutate(toRequest(form))
    }
  }

  return (
    <Dialog title={note ? 'Görüşme notunu düzenle' : 'Görüşme notu ekle'} onClose={onClose} closeOnBackdrop={false}>
      <form className={styles.form} onSubmit={submit} noValidate>
        {mutation.isError ? (
          <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Not kaydedilemedi. Lütfen tekrar deneyin.'}</Alert>
        ) : null}

        <div className={styles.row}>
          <TextField
            label="Görüşme tarihi"
            type="date"
            required
            max={today}
            value={form.meetingDate}
            onChange={(e) => update('meetingDate', e.target.value)}
            error={errors.meetingDate}
          />
          <Select label="Görüşme türü" options={typeOptions} value={form.meetingType} onChange={(e) => update('meetingType', e.target.value as MeetingType)} />
          <Select label="Konu" options={topicOptions} value={form.topic} onChange={(e) => update('topic', e.target.value as MeetingTopic)} />
        </div>

        <TextArea
          label="Görüşme özeti"
          required
          rows={4}
          maxLength={SUMMARY_MAX}
          value={form.summary}
          onChange={(e) => update('summary', e.target.value)}
          error={errors.summary}
        />
        <TextArea
          label="Alınan karar (isteğe bağlı)"
          rows={2}
          maxLength={DECISION_MAX}
          value={form.decision}
          onChange={(e) => update('decision', e.target.value)}
        />
        <TextArea
          label="Sonraki adım (isteğe bağlı)"
          rows={2}
          maxLength={NEXT_STEP_MAX}
          value={form.nextStep}
          onChange={(e) => update('nextStep', e.target.value)}
        />

        {selectableAlerts.length > 0 ? (
          <fieldset className={styles.options}>
            <legend className={styles.legend}>Bu görüşmede konuşulan uyarılar</legend>
            {selectableAlerts.map((alert) => {
              const { title, detail } = describeAlert(alert, alertsQuery.data!.gpaThreshold)
              return (
                <Checkbox
                  key={alert.id}
                  label={`${title} — ${detail}`}
                  checked={form.discussedAlertIds.includes(alert.id)}
                  onChange={(e) =>
                    update(
                      'discussedAlertIds',
                      e.target.checked ? [...form.discussedAlertIds, alert.id] : form.discussedAlertIds.filter((id) => id !== alert.id),
                    )
                  }
                />
              )
            })}
            <p className={styles.helpBlock}>İşaretlenen uyarılar "görüşüldü" olarak bu nota bağlanır.</p>
          </fieldset>
        ) : null}

        <fieldset className={styles.options}>
          <legend className="visually-hidden">Paylaşım ve takip</legend>
          <div>
            <Checkbox
              label="Öğrenciyle paylaş"
              checked={form.isSharedWithStudent}
              onChange={(e) => update('isSharedWithStudent', e.target.checked)}
            />
            <p className={styles.help}>
              Paylaşılırsa öğrenci tarih, tür, konu, özet, karar ve sonraki adımı görür. Takip bilgisi öğrenciye gösterilmez.
            </p>
          </div>
          <div>
            <Checkbox
              label="Takip gerekiyor"
              checked={form.requiresFollowUp}
              onChange={(e) => update('requiresFollowUp', e.target.checked)}
            />
            {form.requiresFollowUp ? (
              <div className={styles.followUpDate}>
                <TextField
                  label="Sonraki görüşme tarihi (isteğe bağlı)"
                  type="date"
                  min={form.meetingDate || undefined}
                  value={form.nextMeetingDate}
                  onChange={(e) => update('nextMeetingDate', e.target.value)}
                  error={errors.nextMeetingDate}
                />
              </div>
            ) : null}
          </div>
        </fieldset>

        <div className={styles.actions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            {note ? 'Değişiklikleri kaydet' : 'Notu kaydet'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
