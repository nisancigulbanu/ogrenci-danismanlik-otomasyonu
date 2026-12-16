import { useMutation, useQuery } from '@tanstack/react-query'
import { Download, Lock } from 'lucide-react'
import { Link, useParams } from 'react-router'
import { archiveApi } from '../../api/archive'
import type { ArchivedStudentDetail } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { ObsPanel } from '../../components/ObsPanel'
import { Spinner } from '../../components/Spinner'
import { documentTypeLabels, formatFileSize, saveBlob } from '../../lib/documents'
import { formatDate, formatDateTimeWithYear, formatGpa, meetingTopicLabels, meetingTypeLabels } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Archive.module.css'
import { ArchiveStatusBadge, type ArchiveMode } from './ArchivePage'

/**
 * Arşivdeki öğrencinin salt okunur kaydı (Salı revizyonu, madde 2): OBİS bilgileri, danışmanlık dönemleri, görüşme
 * notları ve belgeler. Hiçbir düzenleme düğmesi yoktur; sunucu da bu öğrenci için yazma işlemlerini reddeder.
 * Danışman yalnızca kendi yazdığı notları görür (en az yetki), bölüm başkanı tümünü.
 */
export function ArchivedStudentPage({ mode }: { mode: ArchiveMode }) {
  const id = Number(useParams().id)
  const listPath = mode === 'advisor' ? '/arsiv' : '/bolum-arsivi'
  const query = useQuery({
    queryKey: ['archive', 'student', id],
    queryFn: () => archiveApi.student(id),
    enabled: Number.isInteger(id) && id > 0,
  })

  return (
    <>
      <nav className={styles.breadcrumb} aria-label="Konum">
        <Link to={listPath}>Arşiv</Link>
        <span aria-hidden="true">›</span>
        <span>{query.data?.student.fullName ?? 'Öğrenci'}</span>
      </nav>
      {query.isError ? (
        <Alert>{errorText(query.error, 'Arşiv kaydı yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Arşiv kaydı yükleniyor" />
      ) : (
        <ArchivedStudentView detail={query.data} />
      )}
    </>
  )
}

function ArchivedStudentView({ detail }: { detail: ArchivedStudentDetail }) {
  const s = detail.student
  return (
    <div className={styles.page}>
      <p className={styles.readOnly} role="note">
        <Lock size={16} aria-hidden="true" />
        Bu öğrenci arşivde: kayıt salt okunurdur, görüşme notu eklenemez ve düzenlenemez.
      </p>

      <ObsPanel title={s.fullName}>
        <dl className={styles.facts}>
          <div>
            <dt>Öğrenci no</dt>
            <dd>{s.studentNumber}</dd>
          </div>
          <div>
            <dt>Durum</dt>
            <dd>
              <ArchiveStatusBadge student={s} />
            </dd>
          </div>
          <div>
            <dt>Bölüm</dt>
            <dd>{detail.departmentName}</dd>
          </div>
          <div>
            <dt>Sınıf</dt>
            <dd>{s.classYear}</dd>
          </div>
          <div>
            <dt>GANO</dt>
            <dd>{formatGpa(s.gpa)}</dd>
          </div>
          <div>
            <dt>Toplam AKTS</dt>
            <dd>{detail.totalEcts}</dd>
          </div>
          <div>
            <dt>Kayıt tarihi</dt>
            <dd>{formatDate(detail.enrolledOn)}</dd>
          </div>
          <div>
            <dt>Okul e-postası</dt>
            <dd>{detail.email}</dd>
          </div>
        </dl>
      </ObsPanel>

      <div className={styles.grid}>
        <Card title={`Görüşme notları (${detail.meetingNotes.length})`}>
          {detail.ownNotesOnly ? <p className={styles.hint}>Yalnızca sizin yazdığınız notlar gösterilir.</p> : null}
          {detail.meetingNotes.length === 0 ? (
            <p className={styles.muted}>Görüşme notu yok.</p>
          ) : (
            <ul className={styles.list}>
              {detail.meetingNotes.map((n) => (
                <li key={n.id} className={styles.note}>
                  <div className={styles.noteHeader}>
                    <span className={styles.noteTitle}>{n.topicTitle ?? meetingTopicLabels[n.topic]}</span>
                    <span>·</span>
                    <span>{formatDate(n.meetingDate)}</span>
                    <span>·</span>
                    <span>{meetingTypeLabels[n.meetingType]}</span>
                    <span>·</span>
                    <span>{n.author}</span>
                  </div>
                  <p className={styles.noteBody}>{n.summary}</p>
                  {n.decision ? <p className={styles.noteExtra}>Karar: {n.decision}</p> : null}
                  {n.nextStep ? <p className={styles.noteExtra}>Sonraki adım: {n.nextStep}</p> : null}
                </li>
              ))}
            </ul>
          )}
        </Card>

        <div className={styles.page}>
          <Card title="Danışmanlık dönemleri">
            <ul className={styles.list}>
              {detail.assignments.map((a, i) => (
                <li key={i} className={styles.row}>
                  <span className={styles.rowText}>{a.advisorName}</span>
                  <span className={styles.rowMeta}>
                    {formatDate(a.startDate)} – {a.endDate ? formatDate(a.endDate) : 'devam ediyor'}
                  </span>
                </li>
              ))}
            </ul>
          </Card>
          <ArchivedDocumentsCard detail={detail} />
        </div>
      </div>
    </div>
  )
}

function ArchivedDocumentsCard({ detail }: { detail: ArchivedStudentDetail }) {
  const download = useMutation({
    mutationFn: async ({ documentId, fileName }: { documentId: number; fileName: string }) =>
      saveBlob(await archiveApi.downloadDocument(detail.student.id, documentId), fileName),
  })
  return (
    <Card title={`Belgeler (${detail.documents.length})`}>
      {/* Danışman görünümü: yalnızca kendi danışmanlık dönemi bitene kadar yüklenen belgeler (grup kararı) */}
      {detail.ownNotesOnly ? (
        <p className={styles.hint}>Danışmanlık döneminizin sonuna kadar yüklenen belgeler gösterilir.</p>
      ) : null}
      {download.isError ? <Alert>{errorText(download.error, 'Belge indirilemedi.')}</Alert> : null}
      {detail.documents.length === 0 ? (
        <p className={styles.muted}>Belge yok.</p>
      ) : (
        <ul className={styles.list}>
          {detail.documents.map((d) => (
            <li key={d.id} className={styles.row}>
              <span className={styles.rowText}>
                {d.originalFileName}
                <br />
                <span className={styles.rowMeta}>
                  {d.categoryName ?? documentTypeLabels[d.type]} · {formatDateTimeWithYear(d.uploadedAt)} · {formatFileSize(d.sizeBytes)}
                </span>
              </span>
              <Button
                variant="secondary"
                onClick={() => download.mutate({ documentId: d.id, fileName: d.originalFileName })}
                aria-label={`${d.originalFileName} dosyasını indir`}
              >
                <Download size={16} aria-hidden="true" /> İndir
              </Button>
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}
