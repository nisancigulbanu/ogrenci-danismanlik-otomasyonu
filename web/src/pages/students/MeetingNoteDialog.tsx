import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { alertsApi } from '../../api/alerts'
import { appointmentsApi } from '../../api/appointments'
import { ApiError } from '../../api/client'
import { meetingNotesApi } from '../../api/meetingNotes'
import type { Appointment, MeetingNote, MeetingNoteRequest, MeetingTopic, MeetingType } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Checkbox } from '../../components/Checkbox'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { describeAlert } from '../../lib/alerts'
import { formatAppointmentDateTime } from '../../lib/appointments'
import { appointmentTopicLabel, meetingTopicLabels, meetingTypeLabels, todayIsoDate } from '../../lib/format'
import styles from './MeetingNoteDialog.module.css'

// Sunucudaki MeetingNoteRules ile aynı sınırlar (asıl kontrol sunucudadır)
const SUMMARY_MAX = 4000
const DECISION_MAX = 2000
const NEXT_STEP_MAX = 1000
const FOLLOW_UP_REASON_MAX = 300
const TOPIC_TITLE_MAX = 100

interface FormState {
  meetingDate: string
  meetingType: MeetingType
  topic: MeetingTopic
  topicTitle: string
  summary: string
  decision: string
  nextStep: string
  isSharedWithStudent: boolean
  requiresFollowUp: boolean
  /** Takip nedeni (8.1): takip işaretlenince zorunlu */
  followUpReason: string
  nextMeetingDate: string
  /** Bu görüşmede ele alınan uyarılar ("görüşüldü" olarak bu nota bağlanır) */
  discussedAlertIds: number[]
}

type FieldErrors = Partial<Record<'meetingDate' | 'topicTitle' | 'summary' | 'followUpReason' | 'nextMeetingDate', string>>

/** Yeni not için ön doldurulan alanlar (ör. tamamlanan randevudan: tarih, tür, konu). */
export type MeetingNoteInitialValues = Partial<Pick<FormState, 'meetingDate' | 'meetingType' | 'topic' | 'topicTitle'>>

function initialState(note?: MeetingNote, initialValues?: MeetingNoteInitialValues): FormState {
  return {
    meetingDate: note?.meetingDate ?? initialValues?.meetingDate ?? todayIsoDate(),
    meetingType: note?.meetingType ?? initialValues?.meetingType ?? 'InPerson',
    topic: note?.topic ?? initialValues?.topic ?? 'AcademicStatus',
    topicTitle: note?.topicTitle ?? initialValues?.topicTitle ?? '',
    summary: note?.summary ?? '',
    decision: note?.decision ?? '',
    nextStep: note?.nextStep ?? '',
    isSharedWithStudent: note?.isSharedWithStudent ?? false,
    requiresFollowUp: note?.requiresFollowUp ?? false,
    followUpReason: note?.followUpReason ?? '',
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
  if (form.topic === 'Other' && !form.topicTitle.trim()) {
    errors.topicTitle = '"Diğer" konusu için kısa bir konu başlığı yazın.'
  }
  if (!form.summary.trim()) {
    errors.summary = 'Görüşme özetini yazın.'
  }
  if (form.requiresFollowUp && !form.followUpReason.trim()) {
    errors.followUpReason = 'Takip nedenini yazın.'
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
    ...(form.topic === 'Other' ? { topicTitle: form.topicTitle.trim() } : {}),
    summary: form.summary.trim(),
    decision: form.decision.trim() || null,
    nextStep: form.nextStep.trim() || null,
    isSharedWithStudent: form.isSharedWithStudent,
    requiresFollowUp: form.requiresFollowUp,
    followUpReason: form.requiresFollowUp ? form.followUpReason.trim() : null,
    nextMeetingDate: form.requiresFollowUp && form.nextMeetingDate ? form.nextMeetingDate : null,
    discussedAlertIds: form.discussedAlertIds,
  }
}

/** Seçim listesinde gösterilen en fazla geçmiş görüşme sayısı (en yenisi önce). */
const PAST_MEETINGS_SHOWN = 6

/**
 * Yapılmış (tamamlandı) ya da saati geçip sonucu henüz işaretlenmemiş onaylı randevular: not yazılabilecek görüşmeler.
 * Gelmedi, iptal, red ve süresi dolanlar görüşme sayılmaz.
 */
function isHeldMeeting(appointment: Appointment): boolean {
  return appointment.effectiveStatus === 'Completed' || appointment.effectiveStatus === 'AwaitingOutcome'
}

const typeOptions = Object.entries(meetingTypeLabels).map(([value, label]) => ({ value, label }))
const topicOptions = Object.entries(meetingTopicLabels).map(([value, label]) => ({ value, label }))

/**
 * Görüşme notu ekleme/düzenleme penceresi (rapor Senaryo 2, adım 3–5). note verilirse düzenleme yapılır.
 * Yeni notta geçmiş görüşmeler listelenir; notu olan bir görüşme seçilirse o not forma açılır ve kaydedince güncellenir.
 */
export function MeetingNoteDialog({
  studentId,
  note,
  initialValues,
  existingNotes = [],
  onClose,
}: {
  studentId: number
  note?: MeetingNote
  initialValues?: MeetingNoteInitialValues
  /** Öğrencinin yüklü notları: notu olan görüşme "Not var" diye işaretlenir, seçilince o not düzenlenir. */
  existingNotes?: MeetingNote[]
  onClose: () => void
}) {
  const queryClient = useQueryClient()
  // Düzenlenen not: dışarıdan verilen ya da geçmiş görüşme listesinden seçilen (yoksa yeni not)
  const [editing, setEditing] = useState<MeetingNote | undefined>(note)
  const [form, setForm] = useState<FormState>(() => initialState(note, initialValues))
  const [errors, setErrors] = useState<FieldErrors>({})
  const today = todayIsoDate()

  // Seçilebilir uyarılar: henüz görüşülmemiş olanlar + (düzenlemede) bu notta zaten işaretlenmiş olanlar
  const alertsQuery = useQuery({ queryKey: ['alerts', studentId], queryFn: () => alertsApi.forStudent(studentId) })
  const linkedAlertIds = new Set(editing?.discussedAlertIds ?? [])

  // Yeni notta: bu öğrenciyle daha önce yapılmış randevular; birine tıklayınca tarih, tür ve konu dolar
  const pastMeetingsQuery = useQuery({
    queryKey: ['appointments', 'held-for-note', studentId, today],
    queryFn: () => appointmentsApi.list('All', 1, 50, studentId, { to: today }),
    enabled: !note,
  })
  const pastMeetings = (pastMeetingsQuery.data?.items ?? []).filter(isHeldMeeting).slice(0, PAST_MEETINGS_SHOWN)
  // Aynı güne ait not (en yenisi önce gelir); yalnızca kendi yazdığı not düzenlenebilir
  const noteOn = (date: string) => existingNotes.find((n) => n.meetingDate === date)
  const pickMeeting = (appointment: Appointment) => {
    const existing = noteOn(appointment.date)
    setErrors({})
    mutation.reset()
    if (existing?.canEdit) {
      // Notu olan görüşme: notun içeriği forma gelir, kaydedince bu not güncellenir
      setEditing(existing)
      setForm(initialState(existing))
      return
    }
    const meeting = {
      meetingDate: appointment.date,
      meetingType: appointment.meetingType,
      topic: appointment.topic,
      topicTitle: appointment.topic === 'Other' ? (appointment.topicTitle ?? '') : '',
    }
    if (editing) {
      // Başka bir görüşmenin notundan yeni nota geçiş: önceki notun metinleri taşınmaz
      setEditing(undefined)
      setForm(initialState(undefined, meeting))
    } else {
      setForm((current) => ({ ...current, ...meeting }))
    }
  }
  const selectableAlerts = (alertsQuery.data?.items ?? []).filter((a) => a.discussedAt === null || linkedAlertIds.has(a.id))

  const mutation = useMutation({
    mutationFn: (request: MeetingNoteRequest) =>
      editing ? meetingNotesApi.update(editing.id, request) : meetingNotesApi.create(studentId, request),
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
    const found = validateMeetingNote(form, today, editing?.meetingDate)
    setErrors(found)
    if (Object.keys(found).length === 0) {
      mutation.mutate(toRequest(form))
    }
  }

  return (
    <Dialog title={editing ? 'Görüşme notunu düzenle' : 'Görüşme notu ekle'} onClose={onClose} closeOnBackdrop={false}>
      <form className={styles.form} onSubmit={submit} noValidate>
        {mutation.isError ? (
          <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Not kaydedilemedi. Lütfen tekrar deneyin.'}</Alert>
        ) : null}

        {pastMeetings.length > 0 ? (
          <fieldset className={styles.options}>
            <legend className={styles.legend}>Bu öğrenciyle yapılan görüşmeler</legend>
            <div className={styles.meetings}>
              {pastMeetings.map((appointment) => {
                const existing = noteOn(appointment.date)
                const selected = editing
                  ? editing.meetingDate === appointment.date
                  : form.meetingDate === appointment.date && form.meetingType === appointment.meetingType && form.topic === appointment.topic
                return (
                  <button
                    key={appointment.id}
                    type="button"
                    className={`${styles.meeting} ${selected ? styles.meetingSelected : ''}`}
                    aria-pressed={selected}
                    onClick={() => pickMeeting(appointment)}
                  >
                    <span className={styles.meetingWhen}>{formatAppointmentDateTime(appointment.date, appointment.startTime)}</span>
                    <span className={styles.meetingWhat}>
                      {meetingTypeLabels[appointment.meetingType]} · {appointmentTopicLabel(appointment)}
                    </span>
                    {existing ? (
                      <span className={styles.meetingNoted}>{existing.canEdit ? 'Not var · düzenlemek için seçin' : 'Not var (başka danışman)'}</span>
                    ) : null}
                  </button>
                )
              })}
            </div>
            <p className={styles.helpBlock}>
              {editing
                ? 'Bu görüşmenin notu açıldı; kaydedince mevcut not güncellenir. Yeni not için notu olmayan bir görüşme seçin.'
                : 'Seçince tarih, görüşme türü ve konu doldurulur; notu olan görüşme seçilirse o not düzenlenir.'}
            </p>
          </fieldset>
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
          <Select
            label="Konu"
            options={topicOptions}
            value={form.topic}
            onChange={(e) => {
              const nextTopic = e.target.value as MeetingTopic
              update('topic', nextTopic)
              if (nextTopic !== 'Other') setErrors((err) => ({ ...err, topicTitle: undefined }))
            }}
          />
        </div>

        {form.topic === 'Other' ? (
          <TextField
            label="Konu başlığı"
            hint="Görüşülen konuyu kısaca yazın."
            required
            maxLength={TOPIC_TITLE_MAX}
            value={form.topicTitle}
            onChange={(e) => {
              update('topicTitle', e.target.value)
              if (e.target.value.trim()) setErrors((err) => ({ ...err, topicTitle: undefined }))
            }}
            error={errors.topicTitle}
          />
        ) : null}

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
              <div className={styles.followUpFields}>
                <TextArea
                  label="Takip nedeni"
                  hint="Öğrenciyi neden takibe aldığınızı kısaca yazın. Öğrenciye gösterilmez."
                  required
                  rows={2}
                  maxLength={FOLLOW_UP_REASON_MAX}
                  value={form.followUpReason}
                  onChange={(e) => update('followUpReason', e.target.value)}
                  error={errors.followUpReason}
                />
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
              </div>
            ) : null}
          </div>
        </fieldset>

        <div className={styles.actions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            {editing ? 'Değişiklikleri kaydet' : 'Notu kaydet'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
