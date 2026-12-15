import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Download } from 'lucide-react'
import { useState } from 'react'
import { archiveApi } from '../../api/archive'
import type { TermSeason } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import { saveBlob } from '../../lib/documents'
import { formatDate } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Documents.module.css'

/**
 * Danışman veya bölüm başkanı için isteğe bağlı dönem/yıl sonu ZIP arşivi kartı.
 * Hiçbir öğrenci verisini otomatik silmez; danışman isterse kapanmış belge kategorilerini arşive kaldırabilir.
 */
export function ArchiveCard({ mode }: { mode: 'advisor' | 'department' }) {
  const queryClient = useQueryClient()
  const [selectedTerm, setSelectedTerm] = useState('')
  const [includeFormerStudents, setIncludeFormerStudents] = useState(true)
  const [notice, setNotice] = useState<string | null>(null)

  const summary = useQuery({
    queryKey: ['archive', 'summary'],
    queryFn: archiveApi.summary,
  })

  const exportMutation = useMutation({
    mutationFn: async () => {
      const [academicYear, season] = selectedTerm ? selectedTerm.split('|') : []
      const blob = await archiveApi.exportZip({
        academicYear: academicYear || undefined,
        season: (season as TermSeason | undefined) || undefined,
        includeFormerStudents: mode === 'advisor' ? includeFormerStudents : undefined,
      })
      const suffix = academicYear && season ? `${academicYear}-${season.toLowerCase()}` : 'tum-donemler'
      saveBlob(blob, `danismanlik-arsiv-${suffix}.zip`)
    },
    onSuccess: () => setNotice('Resmi yedek ZIP dosyası olarak indirildi.'),
  })

  const archiveCategoriesMutation = useMutation({
    mutationFn: archiveApi.archiveClosedCategories,
    onSuccess: async (result) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['document-categories'] }),
        queryClient.invalidateQueries({ queryKey: ['archive'] }),
      ])
      setNotice(`${result.archivedCount} kapanmış belge kategorisi arşive kaldırıldı.`)
    },
  })

  return (
    <Card title="Resmi yedek (ZIP)">
      {summary.isError ? (
        <Alert>{errorText(summary.error, 'Arşiv özeti yüklenemedi.')}</Alert>
      ) : summary.isPending ? (
        <Spinner label="Arşiv özeti yükleniyor" />
      ) : (
        <div className={styles.archiveBody}>
          <p className={styles.archiveMeta}>
            Kayıtları sistem içinde yukarıdaki listeden görebilirsiniz. Resmi saklama için öğrenci kayıtlarını, görüşme
            notlarını ve belgeleri tek bir ZIP dosyası olarak indirebilirsiniz. Hiçbir kayıt otomatik olarak silinmez.
          </p>
          <p className={styles.archiveMeta}>
            Kapsam: {summary.data.activeStudentCount} öğrenci · {summary.data.meetingNoteCount} görüşme notu ·{' '}
            {summary.data.documentCount} belge
          </p>
          <div className={styles.archiveControls}>
            <Select
              label="Dönem seçimi"
              value={selectedTerm}
              onChange={(e) => setSelectedTerm(e.target.value)}
              options={[
                { value: '', label: 'Tüm dönemler' },
                ...summary.data.terms.map((t) => ({
                  value: `${t.academicYear}|${t.season}`,
                  label: t.label,
                })),
              ]}
            />
            {mode === 'advisor' ? (
              <Checkbox
                label="Danışmanlığı sona eren eski öğrencilerimdeki kendi notlarımı ekle"
                checked={includeFormerStudents}
                onChange={(e) => setIncludeFormerStudents(e.target.checked)}
              />
            ) : null}
          </div>
          {exportMutation.isError ? <Alert>{errorText(exportMutation.error, 'ZIP arşivi oluşturulamadı.')}</Alert> : null}
          {archiveCategoriesMutation.isError ? (
            <Alert>{errorText(archiveCategoriesMutation.error, 'Kategoriler arşive kaldırılamadı.')}</Alert>
          ) : null}
          {notice ? <Alert variant="info">{notice}</Alert> : null}
          <div className={styles.archiveActions}>
            <Button
              variant="primary"
              onClick={() => {
                setNotice(null)
                exportMutation.mutate()
              }}
              loading={exportMutation.isPending}
            >
              <Download size={16} aria-hidden="true" /> Resmi yedek indir
            </Button>
            {mode === 'advisor' && summary.data.closedUnarchivedCategoryCount > 0 ? (
              <Button
                variant="secondary"
                onClick={() => {
                  setNotice(null)
                  archiveCategoriesMutation.mutate()
                }}
                loading={archiveCategoriesMutation.isPending}
              >
                Kapanmış kategorileri arşive kaldır ({summary.data.closedUnarchivedCategoryCount})
              </Button>
            ) : null}
          </div>
          {mode === 'advisor' && summary.data.formerStudents.length > 0 ? (
            <div className={styles.archiveFormerSection}>
              <p className={styles.archiveFormerTitle}>
                Danışmanlığı sona eren öğrencilerdeki kendi görüşme notlarınız ({summary.data.formerStudents.length} öğrenci)
              </p>
              <ul className={styles.archiveFormerList}>
                {summary.data.formerStudents.map((student) => (
                  <li key={student.studentId} className={styles.archiveFormerItem}>
                    <span>
                      {student.fullName} ({student.studentNumber})
                    </span>
                    <span className={styles.archiveMeta}>
                      Bitiş: {formatDate(student.assignedUntil)} · {student.ownMeetingNoteCount} kendi notunuz
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
        </div>
      )}
    </Card>
  )
}
