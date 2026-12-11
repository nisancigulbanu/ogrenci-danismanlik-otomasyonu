import { useQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useMemo, useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { documentCategoriesApi } from '../../../api/documents'
import type { CategoryStudentOption, DocumentCategoryDetail } from '../../../api/types'
import { Card, Checkbox, ChipGroup, DateField, EmptyText } from '../../../components/kit'
import { Alert, AppText, Button, Loading, Screen, TextField } from '../../../components/ui'
import { errorText, useCategoryMutation } from '../../../hooks/mutations'
import { addDaysIso, addMonthsIso } from '../../../lib/dateInput'
import { CATEGORY_NAME_MAX, DESCRIPTION_MAX } from '../../../lib/documents'
import { todayIsoDate } from '../../../lib/format'
import { colors, fontSizes, spacing } from '../../../theme'

/**
 * Yeni belge kategorisi / düzenleme (8.6; web'deki kategori penceresi). "id" parametresi verilirse kategori ve seçili
 * öğrencileri yüklenir. Seçilebilecek öğrenciler danışmanın aktif öğrencileridir; kural sunucuda da denetlenir.
 */
export default function CategoryFormScreen() {
  const { id } = useLocalSearchParams<{ id?: string }>()
  const categoryId = id ? Number(id) : null
  const options = useQuery({ queryKey: ['document-categories', 'student-options'], queryFn: documentCategoriesApi.studentOptions })
  const detail = useQuery({
    queryKey: ['document-categories', categoryId],
    queryFn: () => documentCategoriesApi.get(categoryId!),
    enabled: categoryId !== null,
  })

  if (options.isError || detail.isError) {
    return (
      <Screen inTabs>
        <Alert>{errorText(options.error ?? detail.error, 'Öğrenciler yüklenemedi.')}</Alert>
      </Screen>
    )
  }
  if (options.isPending || (categoryId !== null && detail.isPending)) return <Loading label="Öğrenciler yükleniyor" />
  return <CategoryForm options={options.data} detail={categoryId !== null ? detail.data! : null} />
}

function CategoryForm({ options, detail }: { options: CategoryStudentOption[]; detail: DocumentCategoryDetail | null }) {
  const today = todayIsoDate()
  const [name, setName] = useState(detail?.category.name ?? '')
  const [description, setDescription] = useState(detail?.category.description ?? '')
  const [opensOn, setOpensOn] = useState(detail?.category.opensOn ?? today)
  const [closesOn, setClosesOn] = useState(detail?.category.closesOn ?? addDaysIso(today, 14))
  const [selected, setSelected] = useState<Set<number>>(() => new Set(detail?.students.map((s) => s.studentId) ?? []))
  const [search, setSearch] = useState('')
  const [classYear, setClassYear] = useState('all')
  const [errors, setErrors] = useState<{ name?: string; dates?: string; students?: string }>({})

  // Kategoride olup artık danışmanın öğrencisi olmayanlar da listede kalır (çıkarılabilsin diye)
  const students = useMemo(() => {
    const known = new Set(options.map((o) => o.id))
    const former = (detail?.students ?? [])
      .filter((s) => !known.has(s.studentId))
      .map((s) => ({ id: s.studentId, studentNumber: s.studentNumber, firstName: s.firstName, lastName: s.lastName, classYear: s.classYear, former: true }))
    return [...options.map((o) => ({ ...o, former: false })), ...former]
  }, [options, detail])
  const classYears = [...new Set(students.map((s) => s.classYear))].sort((a, b) => a - b)
  const needle = search.trim().toLocaleLowerCase('tr-TR')
  const visible = students.filter(
    (s) =>
      (classYear === 'all' || s.classYear === Number(classYear)) &&
      (!needle || `${s.firstName} ${s.lastName} ${s.studentNumber}`.toLocaleLowerCase('tr-TR').includes(needle)),
  )

  const mutation = useCategoryMutation(
    (request: Parameters<typeof documentCategoriesApi.create>[0]) =>
      detail ? documentCategoriesApi.update(detail.category.id, request) : documentCategoriesApi.create(request),
    () => router.back(),
  )

  const toggle = (studentId: number, on: boolean) => {
    setSelected((current) => {
      const next = new Set(current)
      if (on) next.add(studentId)
      else next.delete(studentId)
      return next
    })
    setErrors((e) => ({ ...e, students: undefined }))
  }

  const submit = () => {
    const next: typeof errors = {}
    if (!name.trim()) next.name = 'Kategorinin adını yazın.'
    if (!opensOn || !closesOn) next.dates = 'Açılış ve son günü yazın.'
    else if (closesOn < opensOn) next.dates = 'Son gün, açılış gününden önce olamaz.'
    if (selected.size === 0) next.students = 'Kategorinin açılacağı en az bir öğrenci seçin.'
    setErrors(next)
    if (next.name || next.dates || next.students) return
    mutation.mutate({ name: name.trim(), description: description.trim() || null, opensOn, closesOn, studentIds: [...selected] })
  }

  return (
    <Screen inTabs>
      <Card title={detail ? 'Kategoriyi düzenle' : 'Yeni belge kategorisi'}>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Kategori kaydedilemedi.')}</Alert> : null}
        <TextField
          label="Kategori adı"
          placeholder="ör. Staj defteri"
          maxLength={CATEGORY_NAME_MAX}
          value={name}
          onChangeText={(text) => {
            setName(text)
            setErrors((e) => ({ ...e, name: undefined }))
          }}
          error={errors.name}
        />
        <TextField
          label="Açıklama (isteğe bağlı)"
          placeholder="ör. Kurum onay sayfasıyla birlikte yükleyin"
          maxLength={DESCRIPTION_MAX}
          value={description}
          onChangeText={setDescription}
        />
        <DateField
          label="Açılış günü"
          value={opensOn}
          onChange={(value) => {
            setOpensOn(value)
            setErrors((e) => ({ ...e, dates: undefined }))
          }}
          quick={[
            { label: 'Bugün', value: today },
            { label: 'Yarın', value: addDaysIso(today, 1) },
          ]}
        />
        <DateField
          label="Son gün"
          value={closesOn}
          onChange={(value) => {
            setClosesOn(value)
            setErrors((e) => ({ ...e, dates: undefined }))
          }}
          quick={
            opensOn
              ? [
                  { label: '1 hafta', value: addDaysIso(opensOn, 7) },
                  { label: '2 hafta', value: addDaysIso(opensOn, 14) },
                  { label: '1 ay', value: addMonthsIso(opensOn, 1) },
                ]
              : []
          }
          error={errors.dates}
        />
        <AppText style={styles.muted}>
          {detail ? '' : 'Seçtiğiniz öğrencilere sistem içinde bildirim gider; sonradan eklediklerinize de gider. '}
          Son gün yaklaşınca henüz yüklemeyenlere otomatik hatırlatma maili gider.
        </AppText>
      </Card>

      <Card title={`Öğrenciler · ${selected.size} seçildi`}>
        <TextField label="Öğrenci ara" placeholder="Ad, soyad veya numara" value={search} onChangeText={setSearch} />
        <ChipGroup
          label="Sınıf"
          options={[{ value: 'all', label: 'Tümü' }, ...classYears.map((y) => ({ value: String(y), label: `${y}. sınıf` }))]}
          value={classYear}
          onChange={setClassYear}
        />
        <View style={styles.row}>
          <View style={styles.flex}>
            <Button title="Görünenleri seç" small variant="secondary" onPress={() => visible.forEach((s) => toggle(s.id, true))} />
          </View>
          <View style={styles.flex}>
            <Button title="Seçimi temizle" small variant="secondary" onPress={() => setSelected(new Set())} />
          </View>
        </View>
        {visible.length === 0 ? <EmptyText>Aramaya uyan öğrenci yok.</EmptyText> : null}
        {visible.map((s) => (
          <Checkbox
            key={s.id}
            label={`${s.firstName} ${s.lastName} · ${s.studentNumber} · ${s.classYear}. sınıf${s.former ? ' (artık danışmanınız değil)' : ''}`}
            checked={selected.has(s.id)}
            onChange={(on) => toggle(s.id, on)}
          />
        ))}
        {errors.students ? (
          <AppText style={styles.error} accessibilityRole="alert">
            {errors.students}
          </AppText>
        ) : null}
      </Card>

      <Button title={detail ? 'Kaydet' : 'Kategoriyi aç'} onPress={submit} loading={mutation.isPending} />
    </Screen>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  row: { flexDirection: 'row', gap: spacing.sm },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  error: { color: colors.warning, fontSize: fontSizes.sm },
})
