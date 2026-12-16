import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { Download, FileArchive, FileText, Pencil, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { ApiError } from '../../api/client'
import { meetingNotesApi } from '../../api/meetingNotes'
import type { MeetingNote } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { Spinner } from '../../components/Spinner'
import { saveBlob } from '../../lib/documents'
import { appointmentTopicLabel, formatDate, meetingTypeLabels } from '../../lib/format'
import { MeetingNoteDialog, type MeetingNoteInitialValues } from './MeetingNoteDialog'
import { MeetingNotesExportDialog } from './MeetingNotesExportDialog'
import styles from './MeetingNotesTimeline.module.css'

const PAGE_SIZE = 10

/**
 * Öğrenci detayındaki "Danışmanlık kayıtları" kartı: görüşme notları zaman çizelgesi (en yeni üstte).
 * Hangi butonların görüneceğine sunucu karar verir (canCreate / canEdit / canDelete); arayüz yalnızca gizler.
 * Belgeler (3.2) bu karta sekme olarak eklenebilir.
 */
export function MeetingNotesCard({
  studentId,
  studentNumber,
  newNoteValues,
  onNewNoteClosed,
}: {
  studentId: number
  /** Excel dosyasının adında kullanılır (gorusmeler-220201001-…) */
  studentNumber?: string
  /** Verilirse yeni not formu bu değerlerle açılır (tamamlanan randevudan "Görüşme notu yaz"). */
  newNoteValues?: MeetingNoteInitialValues
  onNewNoteClosed?: () => void
}) {
  const [editing, setEditing] = useState<MeetingNote | 'new' | null>(null)
  const [deleting, setDeleting] = useState<MeetingNote | null>(null)
  const [exporting, setExporting] = useState(false)
  // Adreste ön doldurma değerleri varsa yeni not formu açıktır. useState başlangıç değeri yerine her çizimde
  // adresten hesaplanır: sayfa zaten açıkken (öğrenci detayındaki randevu kartından) tıklanınca da açılsın.
  const dialog = editing ?? (newNoteValues ? 'new' : null)

  const query = useInfiniteQuery({
    queryKey: ['meeting-notes', studentId],
    queryFn: ({ pageParam }) => meetingNotesApi.list(studentId, pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: (last) => (last.page * last.pageSize < last.totalCount ? last.page + 1 : undefined),
  })

  const firstPage = query.data?.pages[0]
  const notes = query.data?.pages.flatMap((p) => p.items) ?? []
  const fileStem = studentNumber ?? String(studentId)

  // Görüşme tutanakları (Salı revizyonu, madde 4): tek not ya da tümü (PDF / ZIP), okul logolu
  const minutes = useMutation({
    mutationFn: async (target: { noteId: number; date: string } | { all: 'pdf' | 'zip' }) => {
      if ('noteId' in target) {
        saveBlob(await meetingNotesApi.minutes(target.noteId), `gorusme-tutanagi-${fileStem}-${target.date}.pdf`)
      } else {
        saveBlob(await meetingNotesApi.allMinutes(studentId, target.all), `gorusme-tutanaklari-${fileStem}.${target.all}`)
      }
    },
  })

  return (
    <Card
      title="Danışmanlık kayıtları"
      actions={
        <div className={styles.actions}>
          {/* Görüşmeler Excel'i (8.4): danışman ve bölüm başkanı (salt okunur) alabilir; not yoksa gizli */}
          {firstPage && firstPage.totalCount > 0 ? (
            <>
              <Button variant="secondary" onClick={() => minutes.mutate({ all: 'pdf' })} disabled={minutes.isPending}>
                <FileText size={16} aria-hidden="true" /> Tüm tutanaklar (PDF)
              </Button>
              <Button
                variant="secondary"
                onClick={() => minutes.mutate({ all: 'zip' })}
                disabled={minutes.isPending}
                aria-label="Tüm tutanakları ZIP olarak indir"
              >
                <FileArchive size={16} aria-hidden="true" /> ZIP
              </Button>
              <Button variant="secondary" onClick={() => setExporting(true)}>
                <Download size={16} aria-hidden="true" /> Excel'e aktar
              </Button>
            </>
          ) : null}
          {firstPage?.canCreate ? (
            <Button onClick={() => setEditing('new')}>
              <Plus size={18} aria-hidden="true" /> Not ekle
            </Button>
          ) : null}
        </div>
      }
    >
      {exporting ? (
        <MeetingNotesExportDialog
          scope="Bu öğrencinin görüşmeleri aktarılır."
          fileName={`gorusmeler-${studentNumber ?? studentId}`}
          download={(dates) => meetingNotesApi.exportForStudent(studentId, dates)}
          onClose={() => setExporting(false)}
        />
      ) : null}
      {minutes.isError ? <Alert>{minutes.error instanceof ApiError ? minutes.error.message : 'Tutanak indirilemedi.'}</Alert> : null}
      <div className={styles.tabs}>
        <span className={styles.activeTab}>Görüşme notları{firstPage ? ` (${firstPage.totalCount})` : ''}</span>
      </div>

      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Görüşme notları yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Görüşme notları yükleniyor" />
      ) : notes.length === 0 ? (
        <p className={styles.empty}>
          Henüz görüşme notu yok.{firstPage?.canCreate ? ' Görüşmeden sonra "Not ekle" ile kaydedebilirsiniz.' : ''}
        </p>
      ) : (
        <>
          <ol className={styles.timeline}>
            {notes.map((note, index) => (
              <MeetingNoteEntry
                key={note.id}
                note={note}
                latest={index === 0}
                onEdit={() => setEditing(note)}
                onDelete={() => setDeleting(note)}
                onMinutes={() => minutes.mutate({ noteId: note.id, date: note.meetingDate })}
              />
            ))}
          </ol>
          {query.hasNextPage ? (
            <Button className={styles.more} variant="secondary" onClick={() => query.fetchNextPage()} loading={query.isFetchingNextPage}>
              Daha fazla göster
            </Button>
          ) : null}
        </>
      )}

      {dialog ? (
        <MeetingNoteDialog
          studentId={studentId}
          note={dialog === 'new' ? undefined : dialog}
          initialValues={dialog === 'new' ? newNoteValues : undefined}
          existingNotes={notes}
          onClose={() => {
            setEditing(null)
            onNewNoteClosed?.()
          }}
        />
      ) : null}
      {deleting ? <DeleteNoteDialog studentId={studentId} note={deleting} onClose={() => setDeleting(null)} /> : null}
    </Card>
  )
}

function MeetingNoteEntry({
  note,
  latest,
  onEdit,
  onDelete,
  onMinutes,
}: {
  note: MeetingNote
  latest: boolean
  onEdit: () => void
  onDelete: () => void
  onMinutes: () => void
}) {
  const date = formatDate(note.meetingDate)
  return (
    <li className={styles.entry}>
      <span className={`${styles.dot} ${latest ? styles.dotLatest : ''}`} aria-hidden="true" />
      <div className={styles.content}>
        <div className={styles.header}>
          <p className={styles.meta}>
            <time className={styles.date} dateTime={note.meetingDate}>
              {date}
            </time>
            <span aria-hidden="true">·</span>
            <span>{meetingTypeLabels[note.meetingType]}</span>
            <Badge tone="info">{appointmentTopicLabel(note)}</Badge>
            {note.isSharedWithStudent ? <Badge>Öğrenciyle paylaşıldı</Badge> : null}
            {note.requiresFollowUp ? (
              <Badge tone="warning">Takip{note.nextMeetingDate ? ` · ${formatDate(note.nextMeetingDate)}` : ' gerekiyor'}</Badge>
            ) : null}
          </p>
          <span className={styles.actions}>
            <button type="button" className={styles.action} onClick={onMinutes}>
              <FileText size={15} aria-hidden="true" /> Tutanak indir (PDF)<span className="visually-hidden"> ({date} tarihli not)</span>
            </button>
            {note.canEdit ? (
              <button type="button" className={styles.action} onClick={onEdit}>
                <Pencil size={15} aria-hidden="true" /> Düzenle<span className="visually-hidden"> ({date} tarihli not)</span>
              </button>
            ) : null}
            {note.canDelete ? (
              <button type="button" className={styles.action} onClick={onDelete}>
                <Trash2 size={15} aria-hidden="true" /> Sil<span className="visually-hidden"> ({date} tarihli not)</span>
              </button>
            ) : null}
          </span>
        </div>

        <p className={styles.summary}>{note.summary}</p>
        {note.decision ? (
          <p className={styles.detail}>
            <span className={styles.detailLabel}>Alınan karar:</span> {note.decision}
          </p>
        ) : null}
        {note.nextStep ? (
          <p className={styles.detail}>
            <span className={styles.detailLabel}>Sonraki adım:</span> {note.nextStep}
          </p>
        ) : null}
        {note.requiresFollowUp ? (
          <p className={styles.detail}>
            <span className={styles.detailLabel}>Takip nedeni:</span> {note.followUpReason ?? 'Belirtilmemiş'}
          </p>
        ) : null}

        {/* Yazarın unvanı ve adı not yazılırken kaydedilir (danışman ayrılsa da kaybolmaz) */}
        <p className={styles.author}>
          {note.isByFormerAdvisor ? 'Önceki danışman' : 'Yazan'}: {note.advisorName}
        </p>
      </div>
    </li>
  )
}

/** Silme onayı. Not yalnızca oluşturulduktan sonraki 24 saat içinde silinebilir (sunucu da denetler). */
function DeleteNoteDialog({ studentId, note, onClose }: { studentId: number; note: MeetingNote; onClose: () => void }) {
  const queryClient = useQueryClient()
  const mutation = useMutation({
    mutationFn: () => meetingNotesApi.remove(note.id),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['meeting-notes', studentId] }),
        queryClient.invalidateQueries({ queryKey: ['students'] }),
        // Silinen notta "görüşüldü" işaretlenen uyarılar yeniden açılır
        queryClient.invalidateQueries({ queryKey: ['alerts', studentId] }),
      ])
      onClose()
    },
  })

  return (
    <Dialog title="Görüşme notunu sil" onClose={onClose} size="small">
      <div className={styles.confirm}>
        {mutation.isError ? (
          <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Not silinemedi.'}</Alert>
        ) : null}
        <p>
          {formatDate(note.meetingDate)} tarihli görüşme notu kalıcı olarak silinecek. Bu işlem geri alınamaz.
        </p>
        <div className={styles.confirmActions}>
          <Button variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button onClick={() => mutation.mutate()} loading={mutation.isPending}>
            Notu sil
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
