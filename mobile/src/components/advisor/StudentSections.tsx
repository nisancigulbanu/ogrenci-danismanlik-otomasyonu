import { useInfiniteQuery, useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { alertsApi } from '../../api/alerts'
import { appointmentsApi } from '../../api/appointments'
import { documentsApi, openDocument } from '../../api/documents'
import { infoFormsApi } from '../../api/infoForms'
import { meetingNotesApi } from '../../api/meetingNotes'
import type { MeetingNote, StudentDetail } from '../../api/types'
import { errorText, useNoteMutation } from '../../hooks/mutations'
import { notePath } from '../../lib/advisorNav'
import { describeAlert } from '../../lib/alerts'
import { appointmentBadge, appointmentSubtitle, formatAppointmentDateTime } from '../../lib/appointments'
import {
  appointmentTopicLabel,
  formatDate,
  formatGpa,
  formatLocalDate,
  formatMonthYear,
  isGpaBelow,
  meetingTypeLabels,
  educationTypeLabels,
  studentStatusLabels,
} from '../../lib/format'
import { noteFormParams } from '../../lib/meetingNotes'
import { nextPageParam } from '../../lib/paging'
import { colors, fontSizes, spacing } from '../../theme'
import { DocumentCard, ReviewActions } from '../DocumentCard'
import { InfoFormPdfButton, InfoFormView } from '../infoForm'
import { Badge, Card, Dialog, DialogActions, EmptyText, LinkButton, LoadMore, ObsPanel, StatTile, SubTitle } from '../kit'
import { Alert, AppText, Button, Loading } from '../ui'
import { go } from '../../lib/nav'

const PAGE_SIZE = 10

/* Öğrenci detayının bölümleri (tasarım 6; web'deki StudentDetailPage ve kartları). Yetki kontrolü sunucudadır. */

/** OBİS verisi: gri panel. Danışman GANO eşiğini görür; eşik altı turuncu ve metinli. */
const consentLabels: Record<NonNullable<StudentDetail['consentStatus']>, string> = {
  Given: 'KVKK rızası verildi',
  Pending: 'KVKK rızası bekleniyor',
  Withdrawn: 'KVKK rızası geri alındı',
}

export function ObsSection({ student }: { student: StudentDetail }) {
  const threshold = student.gpaRiskThreshold
  const thresholdText = `${threshold.toFixed(2)} altı`
  return (
    <ObsPanel title="Öğrenci bilgileri" lastSyncedAt={student.obisLastSyncedAt}>
      <View style={styles.identity}>
        <AppText weight="semibold" style={styles.name} accessibilityRole="header">
          {student.firstName} {student.lastName}
        </AppText>
        <AppText style={styles.secondary}>
          {student.studentNumber} · {student.departmentName} · {student.classYear}. sınıf ·{' '}
          {educationTypeLabels[student.educationType]}
        </AppText>
        <AppText style={styles.secondary}>
          {student.email} · Kayıt: {formatMonthYear(student.enrolledOn)}
        </AppText>
        {/* OBİS durum ve işaretleri: renk tek başına anlam taşımaz, her rozetin metni var */}
        <View style={[styles.row, styles.flags]} testID="obs-flags">
          <Badge tone={student.status === 'Active' ? 'success' : 'neutral'}>{studentStatusLabels[student.status]}</Badge>
          {student.canGraduate ? <Badge tone="success">Mezun olabilir</Badge> : null}
          {student.hasDisciplinaryPenalty ? <Badge tone="warning">Disiplin cezası var</Badge> : null}
          {student.exceedsNormalDuration ? <Badge tone="warning">Normal öğrenim süresini aştı</Badge> : null}
        </View>
        {/* KVKK rıza durumu (9.3): danışmanlık verisi, OBS rozetlerinden ayrı; eski sunucu alanı göndermezse gösterilmez */}
        {student.consentStatus ? (
          <View style={[styles.row, styles.flags]}>
            <Badge tone={student.consentStatus === 'Given' ? 'success' : 'warning'}>{consentLabels[student.consentStatus]}</Badge>
          </View>
        ) : null}
      </View>
      <View style={styles.tiles}>
        <StatTile label="GANO" value={formatGpa(student.gpa)} warning={isGpaBelow(student.gpa, threshold)} warningText={thresholdText} />
        <StatTile
          label="Son dönem"
          value={formatGpa(student.lastTermGpa)}
          warning={isGpaBelow(student.lastTermGpa, threshold)}
          warningText={thresholdText}
        />
        <StatTile label="AKTS" value={student.totalEcts} suffix={`/ ${student.graduationEcts}`} />
        <StatTile
          label={student.currentTermLabel ? `Bu dönem (${student.currentTermLabel})` : 'Bu dönem'}
          value={student.currentTermEcts}
          suffix="AKTS"
        />
      </View>

      <SubTitle>Dönem ortalamaları</SubTitle>
      {student.termResults.length === 0 ? <EmptyText>Dönem sonucu yok.</EmptyText> : null}
      {student.termResults.map((term) => {
        const below = isGpaBelow(term.termGpa, threshold)
        return (
          <View key={term.label} style={[styles.row, styles.termRow]}>
            <AppText style={[styles.secondary, styles.flex]}>{term.label}</AppText>
            <AppText weight="semibold" style={below ? styles.warningText : styles.secondary}>
              {formatGpa(term.termGpa)}
            </AppText>
            {below ? <AppText style={styles.warningSmall}>{thresholdText}</AppText> : null}
          </View>
        )
      })}

      {/* Ders listesi, ders notları ve müfredat kapsam dışıdır (5.9); OBİS yalnızca toplamları verir */}
      <EmptyText>Dönem grafiği web uygulamasında.</EmptyText>
    </ObsPanel>
  )
}

/** Uyarılar (beyaz kart; danışmanlık verisi). Görüşülen uyarı "görüşüldü (tarih)" ile gösterilir. */
export function AlertsSection({ studentId }: { studentId: number }) {
  const query = useQuery({ queryKey: ['alerts', studentId], queryFn: () => alertsApi.forStudent(studentId) })
  return (
    <Card title="Uyarılar">
      {query.isPending ? <Loading label="Uyarılar yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Uyarılar yüklenemedi.')}</Alert> : null}
      {query.data && query.data.items.length === 0 ? <EmptyText>Aktif uyarı yok.</EmptyText> : null}
      {query.data?.items.map((alert) => {
        const { title, detail } = describeAlert(alert, query.data.gpaThreshold)
        const discussed = alert.discussedAt
          ? `Görüşüldü (${alert.discussedMeetingDate ? formatDate(alert.discussedMeetingDate) : formatLocalDate(alert.discussedAt)})`
          : null
        return (
          <View key={alert.id} style={styles.item}>
            <View style={styles.row}>
              <AppText weight="semibold" style={discussed ? styles.flex : [styles.flex, styles.warningText]}>
                {title}
              </AppText>
              {discussed ? <Badge tone="success">Görüşüldü</Badge> : <Badge tone="warning">Görüşülmedi</Badge>}
            </View>
            <AppText style={styles.secondary}>{detail}</AppText>
            {discussed ? <AppText style={styles.muted}>{discussed}</AppText> : null}
          </View>
        )
      })}
      {query.data?.followUp ? (
        <View style={styles.item}>
          <AppText weight="semibold">Takipte</AppText>
          <AppText style={styles.secondary}>
            {formatDate(query.data.followUp.meetingDate)} görüşmesinde takip işareti konuldu
            {query.data.followUp.nextMeetingDate ? ` · sonraki görüşme ${formatDate(query.data.followUp.nextMeetingDate)}` : ''}
          </AppText>
          {/* 8.1: takip nedeni; 8.1'den önce işaretlenmiş notlarda yoktur */}
          <AppText style={styles.secondary}>Neden: {query.data.followUp.followUpReason ?? 'Belirtilmemiş'}</AppText>
        </View>
      ) : null}
    </Card>
  )
}

/** Öğrencinin doldurduğu bilgi formu, salt okunur; bölümler kapalı başlar. Doluysa fakülte formu PDF'i açılabilir (6.1). */
export function InfoFormSection({ studentId }: { studentId: number }) {
  const query = useQuery({ queryKey: ['info-form', studentId], queryFn: () => infoFormsApi.getForStudent(studentId) })
  return (
    <Card title="Bilgi formu">
      {query.isPending ? <Loading label="Bilgi formu yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Bilgi formu yüklenemedi.')}</Alert> : null}
      {query.data ? <InfoFormView form={query.data} /> : null}
      {query.data?.status === 'Submitted' ? <InfoFormPdfButton studentId={studentId} /> : null}
    </Card>
  )
}

/** Danışmanlık kayıtları (görüşme notları). Düğmeleri sunucunun bayrakları belirler (canCreate, canEdit, canDelete). */
export function NotesSection({ studentId }: { studentId: number }) {
  const [deleting, setDeleting] = useState<MeetingNote | null>(null)
  const query = useInfiniteQuery({
    queryKey: ['meeting-notes', studentId],
    queryFn: ({ pageParam }) => meetingNotesApi.list(studentId, pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const notes = query.data?.pages.flatMap((p) => p.items) ?? []
  const first = query.data?.pages[0]
  return (
    <Card
      title="Danışmanlık kayıtları"
      actions={first?.canCreate ? <Button title="Not ekle" small onPress={() => go(notePath(studentId))} /> : undefined}
    >
      {query.isPending ? <Loading label="Görüşme notları yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Görüşme notları yüklenemedi.')}</Alert> : null}
      {first && notes.length === 0 ? <EmptyText>Henüz görüşme notu yok.</EmptyText> : null}
      {notes.map((note) => (
        <NoteEntry key={note.id} note={note} onDelete={() => setDeleting(note)} />
      ))}
      <LoadMore shown={notes.length} total={first?.totalCount ?? 0} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
      {deleting ? <DeleteNoteDialog studentId={studentId} note={deleting} onClose={() => setDeleting(null)} /> : null}
    </Card>
  )
}

function NoteEntry({ note, onDelete }: { note: MeetingNote; onDelete: () => void }) {
  const date = formatDate(note.meetingDate)
  return (
    <View style={styles.item}>
      <View style={styles.row}>
        <AppText weight="semibold">{date}</AppText>
        <AppText style={styles.muted}>· {meetingTypeLabels[note.meetingType]}</AppText>
        <Badge tone="info">{appointmentTopicLabel(note)}</Badge>
        {note.isSharedWithStudent ? <Badge>Öğrenciyle paylaşıldı</Badge> : null}
        {note.requiresFollowUp ? (
          <Badge tone="warning">Takip{note.nextMeetingDate ? ` · ${formatDate(note.nextMeetingDate)}` : ' gerekiyor'}</Badge>
        ) : null}
      </View>
      <AppText style={styles.body}>{note.summary}</AppText>
      {note.decision ? (
        <AppText style={styles.secondary}>
          <AppText weight="semibold" style={styles.secondary}>
            Alınan karar:{' '}
          </AppText>
          {note.decision}
        </AppText>
      ) : null}
      {note.nextStep ? (
        <AppText style={styles.secondary}>
          <AppText weight="semibold" style={styles.secondary}>
            Sonraki adım:{' '}
          </AppText>
          {note.nextStep}
        </AppText>
      ) : null}
      {note.requiresFollowUp ? (
        <AppText style={styles.secondary}>
          <AppText weight="semibold" style={styles.secondary}>
            Takip nedeni:{' '}
          </AppText>
          {note.followUpReason ?? 'Belirtilmemiş'}
        </AppText>
      ) : null}
      <AppText style={styles.muted}>
        {note.advisorName}
        {note.isByFormerAdvisor ? ' (önceki danışman)' : ''}
      </AppText>
      {note.canEdit || note.canDelete ? (
        <View style={styles.row}>
          {note.canEdit ? (
            <Button
              title="Düzenle"
              small
              variant="secondary"
              accessibilityLabel={`Düzenle: ${date} notu`}
              onPress={() => go({ pathname: notePath(note.studentId), params: { notId: String(note.id) } })}
            />
          ) : null}
          {note.canDelete ? <Button title="Sil" small variant="secondary" accessibilityLabel={`Sil: ${date} notu`} onPress={onDelete} /> : null}
        </View>
      ) : null}
    </View>
  )
}

function DeleteNoteDialog({ studentId, note, onClose }: { studentId: number; note: MeetingNote; onClose: () => void }) {
  const mutation = useNoteMutation(studentId, () => meetingNotesApi.remove(note.id), onClose)
  return (
    <Dialog title="Görüşme notunu sil" onClose={onClose}>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Not silinemedi.')}</Alert> : null}
      <AppText style={styles.secondary}>{formatDate(note.meetingDate)} tarihli görüşme notu silinecek. Bu işlem geri alınamaz.</AppText>
      <DialogActions confirmLabel="Sil" onCancel={onClose} onConfirm={() => mutation.mutate(undefined)} loading={mutation.isPending} />
    </Dialog>
  )
}

/** Bu danışmanla olan randevular; tamamlananlarda "Görüşme notu yaz" (tarih, tür ve konu dolu açılır). */
export function StudentAppointmentsSection({ studentId }: { studentId: number }) {
  const query = useInfiniteQuery({
    queryKey: ['appointments', 'student', studentId],
    queryFn: ({ pageParam }) => appointmentsApi.list('All', pageParam, PAGE_SIZE, studentId),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0
  return (
    <Card title="Randevular">
      {query.isPending ? <Loading label="Randevular yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Randevular yüklenemedi.')}</Alert> : null}
      {query.data && items.length === 0 ? <EmptyText>Bu öğrenciyle randevunuz yok.</EmptyText> : null}
      {items.map((item) => {
        const badge = appointmentBadge(item)
        return (
          <View key={item.id} style={styles.item}>
            <View style={styles.row}>
              <AppText weight="semibold" style={styles.flex}>
                {formatAppointmentDateTime(item.date, item.startTime)}
              </AppText>
              <Badge tone={badge.tone}>{badge.label}</Badge>
            </View>
            <AppText style={styles.muted}>{appointmentSubtitle(item)}</AppText>
            {item.status === 'Completed' ? (
              <LinkButton
                title="Görüşme notu yaz"
                accessibilityLabel={`Görüşme notu yaz: ${formatAppointmentDateTime(item.date, item.startTime)}`}
                onPress={() => go({ pathname: notePath(studentId), params: noteFormParams(item) })}
              />
            ) : null}
          </View>
        )
      })}
      <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
    </Card>
  )
}

/** Öğrencinin ilettiği belgeler; danışman buradan açar ve inceler (rapor Senaryo 4 adım 3). */
export function StudentDocumentsSection({ studentId }: { studentId: number }) {
  const query = useInfiniteQuery({
    queryKey: ['documents', 'student', studentId],
    queryFn: ({ pageParam }) => documentsApi.list('All', pageParam, PAGE_SIZE, studentId),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const open = useMutation({ mutationFn: openDocument })
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0
  return (
    <>
      <AppText weight="semibold" style={styles.sectionTitle} accessibilityRole="header">
        Belgeler
      </AppText>
      {query.isPending ? <Loading label="Belgeler yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Belgeler yüklenemedi.')}</Alert> : null}
      {open.isError ? <Alert>{errorText(open.error, 'Belge açılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
      {query.data && items.length === 0 ? (
        <Card>
          <EmptyText>Öğrenci henüz belge iletmedi.</EmptyText>
        </Card>
      ) : null}
      {items.map((item) => (
        <DocumentCard
          key={item.id}
          item={item}
          opening={open.isPending && open.variables?.id === item.id}
          onOpen={() => open.mutate(item)}
          actions={<ReviewActions item={item} />}
        />
      ))}
      <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
    </>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  identity: { gap: 2 },
  name: { fontSize: fontSizes.page },
  row: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.sm },
  flags: { marginTop: spacing.xs, gap: spacing.xs },
  tiles: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  item: { gap: 2, paddingVertical: spacing.sm, borderTopWidth: 1, borderTopColor: colors.border },
  termRow: { paddingVertical: spacing.xs },
  body: { fontSize: fontSizes.md, color: colors.text, lineHeight: 21 },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  warningText: { fontSize: fontSizes.md, color: colors.warning },
  warningSmall: { fontSize: fontSizes.sm, color: colors.warning },
  sectionTitle: { fontSize: fontSizes.title },
})
