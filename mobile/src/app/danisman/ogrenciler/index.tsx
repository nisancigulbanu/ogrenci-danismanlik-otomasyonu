import { useInfiniteQuery } from '@tanstack/react-query'
import { useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { Pressable, StyleSheet, TextInput, View } from 'react-native'
import { studentsApi, type StudentListParams } from '../../../api/students'
import type { StudentListItem } from '../../../api/types'
import { Badge, Card, ChipGroup, EmptyText, LoadMore } from '../../../components/kit'
import { Alert, AppText, Loading, Screen } from '../../../components/ui'
import { errorText } from '../../../hooks/mutations'
import { useDebouncedValue } from '../../../hooks/useDebouncedValue'
import { useRefreshOnFocus } from '../../../hooks/useRefreshOnFocus'
import { studentPath } from '../../../lib/advisorNav'
import { formatDate, formatGpa, studentStatusLabels } from '../../../lib/format'
import { nextPageParam } from '../../../lib/paging'
import { colors, fontSizes, fonts, radii, spacing } from '../../../theme'
import { go } from '../../../lib/nav'

const PAGE_SIZE = 20

type StatusKey = '' | 'dikkat' | 'normal'
const statusOptions: { value: StatusKey; label: string }[] = [
  { value: '', label: 'Tümü' },
  { value: 'dikkat', label: 'Dikkat' },
  { value: 'normal', label: 'Normal' },
]
const statusValue: Record<StatusKey, StudentListParams['status']> = { '': undefined, dikkat: 'attention', normal: 'normal' }
const classOptions = [{ value: '', label: 'Tümü' }, ...[1, 2, 3, 4].map((y) => ({ value: String(y), label: `${y}. sınıf` }))]

/**
 * Öğrencilerim (tasarım 5, rapor Senaryo 1 adım 4; web'deki StudentListPage). Sunucu yalnızca danışmanın aktif
 * öğrencilerini döner. Arama ad veya numaraya göre, 300 ms bekledikten sonra gider. GANO aralığı filtresi web'dedir.
 */
export default function AdvisorStudents() {
  const params = useLocalSearchParams<{ durum?: string }>()
  const [status, setStatus] = useState<StatusKey>(params.durum === 'dikkat' || params.durum === 'normal' ? params.durum : '')
  const [classYear, setClassYear] = useState('')
  const [searchText, setSearchText] = useState('')
  const search = useDebouncedValue(searchText.trim())

  const filters: StudentListParams = {
    search: search || undefined,
    status: statusValue[status],
    classYear: classYear ? Number(classYear) : undefined,
  }
  const query = useInfiniteQuery({
    queryKey: ['students', filters],
    queryFn: ({ pageParam }) => studentsApi.list({ ...filters, page: pageParam, pageSize: PAGE_SIZE }),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  useRefreshOnFocus(query.refetch)

  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      <TextInput
        accessibilityLabel="Öğrenci ara"
        placeholder="Ad veya öğrenci numarası"
        placeholderTextColor={colors.textMuted}
        value={searchText}
        onChangeText={setSearchText}
        autoCorrect={false}
        returnKeyType="search"
        style={styles.search}
      />
      <ChipGroup label="Durum" options={statusOptions} value={status} onChange={setStatus} />
      <ChipGroup label="Sınıf" options={classOptions} value={classYear} onChange={setClassYear} />

      {query.isError ? <Alert>{errorText(query.error, 'Öğrenciler yüklenemedi.')}</Alert> : null}
      {query.isPending ? (
        <Loading label="Öğrenciler yükleniyor" />
      ) : (
        <>
          <AppText style={styles.count} accessibilityLiveRegion="polite">
            {total} öğrenci
          </AppText>
          <Card>
            {items.length === 0 && !query.isError ? <EmptyText>Bu ölçütlere uyan öğrenci yok.</EmptyText> : null}
            {items.map((s, i) => (
              <StudentRow key={s.id} student={s} last={i === items.length - 1} />
            ))}
          </Card>
          <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
        </>
      )}
    </Screen>
  )
}

function StudentRow({ student, last }: { student: StudentListItem; last: boolean }) {
  const name = `${student.firstName} ${student.lastName}`
  const gpaText = `GANO ${formatGpa(student.gpa)}`
  const atRisk = student.gpaAtRisk === true
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={[
        name,
        student.studentNumber,
        `${student.classYear}. sınıf`,
        atRisk ? `${gpaText}, eşik altı` : gpaText,
        student.requiresAttention ? 'dikkat gerektiriyor' : null,
      ]
        .filter(Boolean)
        .join(', ')}
      onPress={() => go(studentPath(student.id))}
      style={({ pressed }) => [styles.row, !last && styles.divider, pressed && styles.pressed]}
    >
      <View style={styles.rowTop}>
        <AppText weight="semibold" style={styles.flex}>
          {name}
        </AppText>
        {student.requiresAttention ? <Badge tone="warning">Dikkat</Badge> : null}
        {student.status !== 'Active' ? <Badge>{studentStatusLabels[student.status]}</Badge> : null}
      </View>
      <AppText style={styles.muted}>
        {student.studentNumber} · {student.classYear}. sınıf ·{' '}
        {student.lastMeetingDate ? `Son görüşme ${formatDate(student.lastMeetingDate)}` : 'Görüşme yok'}
      </AppText>
      <View style={styles.rowTop}>
        <AppText weight="medium" style={atRisk ? styles.warningText : styles.secondary}>
          {gpaText}
        </AppText>
        {atRisk ? <AppText style={styles.warningSmall}>eşik altı</AppText> : null}
        {student.totalEcts !== null ? (
          <AppText style={styles.muted}>
            · {student.totalEcts} / {student.graduationEcts} AKTS
          </AppText>
        ) : null}
      </View>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  search: {
    minHeight: 48,
    borderWidth: 1,
    borderColor: colors.borderInput,
    borderRadius: radii.md,
    backgroundColor: colors.surface,
    paddingHorizontal: spacing.md,
    fontSize: fontSizes.lg,
    fontFamily: fonts.regular,
    color: colors.text,
  },
  count: { fontSize: fontSizes.sm, color: colors.textMuted },
  row: { gap: 2, paddingVertical: spacing.md },
  divider: { borderBottomWidth: 1, borderBottomColor: colors.divider },
  pressed: { opacity: 0.7 },
  rowTop: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, flexWrap: 'wrap' },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  warningText: { fontSize: fontSizes.md, color: colors.warning },
  warningSmall: { fontSize: fontSizes.sm, color: colors.warning },
})
