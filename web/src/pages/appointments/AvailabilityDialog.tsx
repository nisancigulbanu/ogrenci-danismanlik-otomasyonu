import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus, Trash2 } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { availabilityApi } from '../../api/appointments'
import type { Appointment, AvailabilityResponse, AvailabilityWindow, DayOfWeek } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import { appointmentBadge, dayOfWeekLabels, formatAppointmentDateTime, formatTime, workDays } from '../../lib/appointments'
import styles from './Appointments.module.css'
import { errorText } from './useAppointmentMutation'

const dayOptions = workDays.map((d) => ({ value: d, label: dayOfWeekLabels[d] }))

/** 08:00–20:00 arası, dilim süresinin katı saatler ("08:00:00", "08:20:00" …). */
function timeOptions(slotMinutes: number) {
  const options: { value: string; label: string }[] = []
  for (let minutes = 8 * 60; minutes <= 20 * 60; minutes += slotMinutes) {
    const value = `${String(Math.floor(minutes / 60)).padStart(2, '0')}:${String(minutes % 60).padStart(2, '0')}:00`
    options.push({ value, label: formatTime(value) })
  }
  return options
}

/** Haftalık müsaitlik düzenleyici. Kurallar (hafta içi, 08–20, dilim ızgarası, çakışmama) sunucuda denetlenir. */
export function AvailabilityDialog({ onClose }: { onClose: () => void }) {
  const query = useQuery({ queryKey: ['availability'], queryFn: availabilityApi.mine })
  return (
    <Dialog title="Müsait saatlerim" onClose={onClose} closeOnBackdrop={false}>
      {query.isError ? (
        <Alert>{errorText(query.error, 'Müsait saatler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Müsait saatler yükleniyor" />
      ) : (
        <AvailabilityForm initial={query.data} onClose={onClose} />
      )}
    </Dialog>
  )
}

function AvailabilityForm({ initial, onClose }: { initial: AvailabilityResponse; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [windows, setWindows] = useState<AvailabilityWindow[]>(initial.windows)
  // Kaydetmeden önce bulunan, yeni aralıkların dışında kalacak randevular (varsa onay adımı gösterilir)
  const [outside, setOutside] = useState<Appointment[] | null>(null)
  const times = timeOptions(initial.slotMinutes)
  const mutation = useMutation({
    mutationFn: availabilityApi.replace,
    onSuccess: async (saved) => {
      queryClient.setQueryData(['availability'], saved)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['appointment-slots'] }),
        // "Müsait saatlerinizin dışında kalan randevular" bölümü
        queryClient.invalidateQueries({ queryKey: ['appointments'] }),
      ])
      onClose()
    },
  })
  const impact = useMutation({
    mutationFn: availabilityApi.impact,
    onSuccess: (result, checked) => {
      if (result.outsideAppointments.length === 0) {
        mutation.mutate(checked)
      } else {
        setOutside(result.outsideAppointments)
      }
    },
  })

  const update = (index: number, change: Partial<AvailabilityWindow>) =>
    setWindows((current) => current.map((w, i) => (i === index ? { ...w, ...change } : w)))

  const submit = (event: FormEvent) => {
    event.preventDefault()
    impact.mutate(windows)
  }

  if (outside) {
    return (
      <div className={styles.dialogForm}>
        <Alert>
          Bu değişiklik {outside.length} randevuyu müsait saatlerinizin dışında bırakıyor. Randevular silinmez; kaydettikten sonra
          Randevular sayfasındaki "Müsait saatlerinizin dışında kalan randevular" bölümünden öğrenciye yeni saat önerebilir ya da
          randevuyu iptal edebilirsiniz.
        </Alert>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Müsait saatler kaydedilemedi.')}</Alert> : null}
        <ul className={styles.impactList} aria-label="Dışarıda kalacak randevular">
          {outside.map((item) => (
            <li key={item.id}>
              <strong>
                {item.studentFirstName} {item.studentLastName}
              </strong>{' '}
              · {formatAppointmentDateTime(item.date, item.startTime)} · {appointmentBadge(item).label}
            </li>
          ))}
        </ul>
        <div className={styles.dialogActions}>
          <Button type="button" variant="secondary" onClick={() => setOutside(null)} disabled={mutation.isPending}>
            Geri dön
          </Button>
          <Button type="button" loading={mutation.isPending} onClick={() => mutation.mutate(windows)}>
            Yine de kaydet
          </Button>
        </div>
      </div>
    )
  }

  return (
    <form className={styles.dialogForm} onSubmit={submit} noValidate>
      <p>
        Her hafta tekrarlanan müsait aralıklarınızı girin. Aralıklar {initial.slotMinutes} dakikalık randevu dilimlerine bölünür. Mevcut
        randevular silinmez; yeni aralıkların dışında kalan randevu olursa kaydetmeden önce gösterilir.
      </p>
      {mutation.isError || impact.isError ? (
        <Alert>{errorText(mutation.error ?? impact.error, 'Müsait saatler kaydedilemedi.')}</Alert>
      ) : null}

      {windows.length === 0 ? <p className={styles.empty}>Tanımlı müsait saatiniz yok; öğrenciler randevu talep edemez.</p> : null}
      <ul className={styles.windowList}>
        {windows.map((window, index) => (
          <li key={index} className={styles.windowRow}>
            <Select
              label={`Gün ${index + 1}`}
              options={dayOptions}
              value={window.dayOfWeek}
              onChange={(e) => update(index, { dayOfWeek: e.target.value as DayOfWeek })}
            />
            <Select
              label="Başlangıç"
              options={times.slice(0, -1)}
              value={window.startTime}
              onChange={(e) => update(index, { startTime: e.target.value })}
            />
            <Select label="Bitiş" options={times.slice(1)} value={window.endTime} onChange={(e) => update(index, { endTime: e.target.value })} />
            <button
              type="button"
              className={styles.iconButton}
              onClick={() => setWindows((current) => current.filter((_, i) => i !== index))}
              aria-label={`${dayOfWeekLabels[window.dayOfWeek]} ${formatTime(window.startTime)}–${formatTime(window.endTime)} aralığını kaldır`}
            >
              <Trash2 size={18} aria-hidden="true" />
            </button>
          </li>
        ))}
      </ul>
      <div>
        <Button
          type="button"
          variant="secondary"
          onClick={() => setWindows((current) => [...current, { dayOfWeek: 'Monday', startTime: '10:00:00', endTime: '11:00:00' }])}
        >
          <Plus size={16} aria-hidden="true" /> Aralık ekle
        </Button>
      </div>

      <div className={styles.dialogActions}>
        <Button type="button" variant="secondary" onClick={onClose}>
          Vazgeç
        </Button>
        <Button type="submit" loading={impact.isPending || mutation.isPending}>
          Kaydet
        </Button>
      </div>
    </form>
  )
}
