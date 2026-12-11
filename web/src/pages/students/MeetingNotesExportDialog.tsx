import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { termsApi } from '../../api/students'
import { Alert } from '../../components/Alert'
import { KvkkNote } from '../../components/KvkkNote'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { TextField } from '../../components/TextField'
import { saveBlob } from '../../lib/documents'
import { todayIsoDate } from '../../lib/format'
import {
  defaultMeetingExportRange,
  meetingExportDates,
  meetingExportRangeOptions,
  type MeetingExportDates,
  type MeetingExportRange,
} from '../../lib/meetingExport'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './MeetingNotesExportDialog.module.css'

/**
 * Görüşmeleri Excel'e aktarma penceresi (8.4): tarih aralığı seçilir, dosya iner. Öğrenci listesi (filtreli öğrenciler)
 * ve öğrenci detayı (tek öğrenci) aynı pencereyi kullanır; hangi öğrencilerin dahil olduğunu `scope` metni anlatır.
 * Dosyada not metinleri de bulunur; yetki ve aralık doğrulaması sunucudadır.
 */
export function MeetingNotesExportDialog({
  scope,
  fileName,
  download,
  onClose,
}: {
  /** ör. "Ekrandaki filtrelere uyan 12 öğrencinin görüşmeleri aktarılır." */
  scope: string
  /** İnen dosyanın adı, uzantısız (tarih eklenir) */
  fileName: string
  download: (dates: MeetingExportDates) => Promise<Blob>
  onClose: () => void
}) {
  const term = useQuery({ queryKey: ['current-term'], queryFn: termsApi.current, staleTime: 60 * 60 * 1000 })
  const [chosen, setChosen] = useState<MeetingExportRange>()
  const [custom, setCustom] = useState<MeetingExportDates>({})
  const [error, setError] = useState<string>()
  // Dönem bilgisi gelene kadar seçim yapılmadıysa varsayılan dönemden hesaplanır
  const range = chosen ?? defaultMeetingExportRange(term.data)

  const exportFile = useMutation({
    mutationFn: download,
    onSuccess: (blob) => {
      saveBlob(blob, `${fileName}-${todayIsoDate()}.xlsx`)
      onClose()
    },
  })

  const submit = () => {
    const result = meetingExportDates(range, term.data, custom)
    if (result.error) setError(result.error)
    else exportFile.mutate(result.dates!)
  }

  return (
    <Dialog title="Görüşmeleri Excel'e aktar" onClose={onClose} size="small">
      <form
        className={styles.form}
        onSubmit={(e) => {
          e.preventDefault()
          submit()
        }}
        noValidate
      >
        <p className={styles.text}>{scope}</p>
        <Select
          label="Tarih aralığı"
          options={meetingExportRangeOptions(term.data)}
          value={range}
          disabled={term.isPending}
          onChange={(e) => {
            setChosen(e.target.value as MeetingExportRange)
            setError(undefined)
          }}
        />
        {range === 'custom' ? (
          <div className={styles.dates}>
            <TextField
              label="Başlangıç"
              type="date"
              value={custom.from ?? ''}
              onChange={(e) => {
                setCustom((c) => ({ ...c, from: e.target.value }))
                setError(undefined)
              }}
            />
            <TextField
              label="Bitiş"
              type="date"
              value={custom.to ?? ''}
              onChange={(e) => {
                setCustom((c) => ({ ...c, to: e.target.value }))
                setError(undefined)
              }}
            />
          </div>
        ) : null}
        <p className={styles.hint}>
          Dosyada görüşme notlarının metinleri de bulunur; kişisel bilgi içerebilir, paylaşırken dikkat edin.
        </p>
        {error ? <Alert>{error}</Alert> : null}
        <KvkkNote>
          Dosya öğrencilerin kişisel verilerini içerir: yalnızca kurumsal ortamda saklayın, işiniz bitince silin. Aktarma işlem
          kaydına yazılır.
        </KvkkNote>
        {exportFile.isError ? <Alert>{errorText(exportFile.error, 'Excel dosyası oluşturulamadı.')}</Alert> : null}
        <div className={styles.buttons}>
          <Button variant="secondary" type="button" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={exportFile.isPending} disabled={term.isPending}>
            İndir
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
