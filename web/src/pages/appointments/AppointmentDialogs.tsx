import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { appointmentsApi } from '../../api/appointments'
import type { Appointment } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { Spinner } from '../../components/Spinner'
import { TextArea } from '../../components/TextArea'
import { WeekSlotPicker, type SelectedSlot } from '../../components/WeekSlotPicker'
import { formatAppointmentDateTime, formatSlotLong } from '../../lib/appointments'
import styles from './Appointments.module.css'
import { errorText, useAppointmentMutation } from './useAppointmentMutation'

const NOTE_MAX = 500

/** Açıklamalı onay penceresi: talebi reddetme, randevuyu iptal etme. Açıklama zorunluysa boş gönderilemez. */
export function NoteActionDialog({
  title,
  description,
  confirmLabel,
  noteLabel,
  noteRequired = false,
  action,
  onClose,
}: {
  title: string
  description: string
  confirmLabel: string
  noteLabel: string
  noteRequired?: boolean
  action: (note: string | null) => Promise<Appointment>
  onClose: () => void
}) {
  const [note, setNote] = useState('')
  const [error, setError] = useState<string>()
  const mutation = useAppointmentMutation(action, onClose)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const trimmed = note.trim()
    if (noteRequired && !trimmed) {
      setError('Öğrenciye bir açıklama yazın.')
      return
    }
    mutation.mutate(trimmed || null)
  }

  return (
    <Dialog title={title} onClose={onClose} size="small" closeOnBackdrop={false}>
      <form className={styles.dialogForm} onSubmit={submit} noValidate>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'İşlem yapılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
        <p>{description}</p>
        <TextArea
          label={noteRequired ? noteLabel : `${noteLabel} (isteğe bağlı)`}
          rows={3}
          maxLength={NOTE_MAX}
          value={note}
          required={noteRequired}
          onChange={(e) => {
            setNote(e.target.value)
            setError(undefined)
          }}
          error={error}
        />
        <div className={styles.dialogActions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            {confirmLabel}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/**
 * "Başka saat öner": danışman kendi müsait dilimlerinden birini seçer; öğrenci kabul edince randevu onaylanır.
 * Dilimlerin doluluğunu sunucu hesaplar (bu talebin kendi dilimi de dolu görünür).
 */
export function ProposeDialog({
  appointment,
  onClose,
}: {
  appointment: Pick<Appointment, 'id' | 'studentFirstName' | 'studentLastName' | 'date' | 'startTime'> & { status?: Appointment['status'] }
  onClose: () => void
}) {
  // Onaylı randevu müsait saatlerin dışında kaldığı için yeni saat öneriliyor: öğrenci nedenini bilmeli (sunucu da ister)
  const rescheduling = appointment.status === 'Approved'
  const [week, setWeek] = useState<string | undefined>(appointment.date)
  const [selected, setSelected] = useState<SelectedSlot | null>(null)
  const [note, setNote] = useState('')
  const [error, setError] = useState<string>()
  const slots = useQuery({ queryKey: ['appointment-slots', week], queryFn: () => appointmentsApi.slots(week) })
  const mutation = useAppointmentMutation(
    (slot: SelectedSlot) =>
      appointmentsApi.propose(appointment.id, { date: slot.date, startTime: slot.startTime, note: note.trim() || null }),
    onClose,
  )

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (!selected) {
      setError('Önermek için bir saat seçin.')
      return
    }
    if (rescheduling && !note.trim()) {
      setError('Öğrenciye saatin neden değiştiğini kısaca yazın.')
      return
    }
    mutation.mutate(selected)
  }

  return (
    <Dialog title={rescheduling ? 'Yeni saat öner' : 'Başka saat öner'} onClose={onClose} closeOnBackdrop={false}>
      <form className={styles.dialogForm} onSubmit={submit} noValidate>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Saat önerilemedi. Lütfen tekrar deneyin.')}</Alert> : null}
        {rescheduling ? (
          <p>
            {appointment.studentFirstName} {appointment.studentLastName} ile{' '}
            {formatAppointmentDateTime(appointment.date, appointment.startTime)} randevusu müsait saatlerinizin dışında kaldı. Önerdiğiniz
            saat öğrencinin onayına gider; öğrenci kabul edince randevu yeni saatte yeniden onaylanır.
          </p>
        ) : (
          <p>
            {appointment.studentFirstName} {appointment.studentLastName} ·{' '}
            {formatAppointmentDateTime(appointment.date, appointment.startTime)} için talep. Öğrenci önerdiğiniz saati kabul edince
            randevu onaylanır.
          </p>
        )}
        {slots.isError ? (
          <Alert>{errorText(slots.error, 'Müsait saatler yüklenemedi.')}</Alert>
        ) : slots.isPending ? (
          <Spinner label="Müsait saatler yükleniyor" />
        ) : slots.data.slots.length === 0 && slots.data.weekStart === slots.data.firstWeekStart ? (
          <Alert variant="info">Tanımlı müsait saatiniz yok. Önce "Müsait saatlerim" bölümünden haftalık saatlerinizi ekleyin.</Alert>
        ) : (
          <WeekSlotPicker
            data={slots.data}
            selected={selected}
            onSelect={(slot) => {
              setSelected(slot)
              setError(undefined)
            }}
            onWeekChange={setWeek}
            busy={slots.isFetching}
          />
        )}
        {selected ? (
          <div className={styles.selectedBox}>
            <span className={styles.selectedLabel}>Önerilen saat</span>
            <span className={styles.selectedValue}>{formatSlotLong(selected.date, selected.startTime, selected.endTime)}</span>
          </div>
        ) : null}
        {error ? (
          <p className={styles.fieldError} role="alert">
            {error}
          </p>
        ) : null}
        <TextArea
          label={rescheduling ? 'Öğrenciye açıklama' : 'Öğrenciye not (isteğe bağlı)'}
          rows={2}
          maxLength={NOTE_MAX}
          value={note}
          onChange={(e) => {
            setNote(e.target.value)
            setError(undefined)
          }}
        />
        <div className={styles.dialogActions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            Saati öner
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
