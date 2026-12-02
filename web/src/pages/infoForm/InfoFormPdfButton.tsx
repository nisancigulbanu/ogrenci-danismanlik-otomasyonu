import { useMutation } from '@tanstack/react-query'
import { FileDown } from 'lucide-react'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { saveBlob } from '../../lib/documents'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './InfoForm.module.css'

/**
 * Bilgi formunu fakültenin basılı formu (TF-ÖİŞL-13) düzeninde PDF olarak indirir (6.1). PDF sunucuda üretilir;
 * yetki de orada denetlenir (danışman/bölüm başkanı indirmesi kayda geçer).
 */
export function InfoFormPdfButton({ load, fileName }: { load: () => Promise<Blob>; fileName: string }) {
  const download = useMutation({
    mutationFn: load,
    onSuccess: (blob) => saveBlob(blob, fileName),
  })
  return (
    <div className={styles.pdfAction}>
      <Button variant="secondary" onClick={() => download.mutate()} loading={download.isPending}>
        <FileDown size={16} aria-hidden="true" /> PDF indir
      </Button>
      {download.isError ? <Alert>{errorText(download.error, 'PDF oluşturulamadı.')}</Alert> : null}
    </div>
  )
}
