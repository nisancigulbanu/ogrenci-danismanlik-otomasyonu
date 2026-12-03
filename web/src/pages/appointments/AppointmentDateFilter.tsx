import { Select } from '../../components/Select'
import { TextField } from '../../components/TextField'
import { appointmentDatePresetLabels, type AppointmentDatePreset } from '../../lib/appointments'
import styles from './AppointmentDateFilter.module.css'
import type { AppointmentDateFilterState } from './useAppointmentDateFilter'

const presetOptions = Object.entries(appointmentDatePresetLabels).map(([value, label]) => ({ value, label }))

/** Randevu listelerinin tarih filtresi; durum useAppointmentDateFilter'dadır. */
export function AppointmentDateFilter({ filter }: { filter: AppointmentDateFilterState }) {
  return (
    <div className={styles.filters}>
      <Select
        label="Tarih"
        options={presetOptions}
        value={filter.preset}
        onChange={(e) => filter.setPreset(e.target.value as AppointmentDatePreset)}
      />
      {filter.preset === 'custom' ? (
        <>
          <TextField
            label="Başlangıç"
            type="date"
            value={filter.custom.from}
            max={filter.custom.to || undefined}
            onChange={(e) => filter.setCustom('from', e.target.value)}
          />
          <TextField
            label="Bitiş"
            type="date"
            value={filter.custom.to}
            min={filter.custom.from || undefined}
            onChange={(e) => filter.setCustom('to', e.target.value)}
            error={filter.rangeError}
          />
        </>
      ) : null}
    </div>
  )
}
