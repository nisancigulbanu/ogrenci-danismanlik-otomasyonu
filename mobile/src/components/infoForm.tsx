import { useState, type ReactNode } from 'react'
import { Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { ChevronDown, ChevronRight } from 'lucide-react-native'
import type { InfoFormResponse, ParentInfo, ProvinceItem, ScholarshipItem } from '../api/types'
import { formatDate, formatLocalDate } from '../lib/format'
import {
  bloodTypeLabels,
  describeScholarship,
  educationLevelLabels,
  employmentStatusLabels,
  familyHomeLabels,
  formatAmount,
  genderLabels,
  housingLabels,
  maritalStatusLabels,
  parentsRelationshipLabels,
  studentEmploymentLabels,
  yesNo,
} from '../lib/infoForm'
import { colors, controlHeight, fontSizes, radii, spacing } from '../theme'
import { Badge, ChipGroup, Dialog, EmptyText } from './kit'
import { StudentPhotoView } from './photo'
import { AppText, Button, TextField } from './ui'

/*
 * Bilgi formu (5.4) mobil parçaları: seçim alanları, il seçici ve salt okunur görünüm (danışman).
 * Yeni paket kullanılmaz: açılır liste yerine seçim çipleri, 81 il için aramalı pencere.
 */

/** Etiket → seçenek listesi (çipler için). */
export function choices<T extends string>(labels: Record<T, string>): { value: string; label: string }[] {
  return (Object.entries(labels) as [T, string][]).map(([value, label]) => ({ value, label }))
}

/** Tekli seçim + hata metni. value '' ise henüz seçilmemiştir. */
export function ChoiceField({
  label,
  options,
  value,
  onChange,
  error,
}: {
  label: string
  options: { value: string; label: string }[]
  value: string
  onChange: (value: string) => void
  error?: string
}) {
  return (
    <View>
      <ChipGroup label={label} options={options} value={value} onChange={onChange} />
      {error ? <AppText style={styles.error}>{error}</AppText> : null}
    </View>
  )
}

const yesNoOptions = [
  { value: 'true', label: 'Evet' },
  { value: 'false', label: 'Hayır' },
]

/** Evet/Hayır sorusu; varsayılan cevap yoktur (zorunlu sorularda öğrenci açıkça seçer). */
export function YesNoField({ label, value, onChange, error }: { label: string; value: string; onChange: (value: string) => void; error?: string }) {
  return <ChoiceField label={label} options={yesNoOptions} value={value} onChange={onChange} error={error} />
}

/** İl seçimi: dokununca aramalı liste açılır. value plaka kodu (metin) ya da ''. */
export function ProvinceField({
  label,
  provinces,
  value,
  onChange,
  error,
}: {
  label: string
  provinces: ProvinceItem[]
  value: string
  onChange: (value: string) => void
  error?: string
}) {
  const [open, setOpen] = useState(false)
  const [search, setSearch] = useState('')
  const selected = provinces.find((p) => String(p.code) === value)
  const needle = search.trim().toLocaleLowerCase('tr-TR')
  const matches = needle ? provinces.filter((p) => p.name.toLocaleLowerCase('tr-TR').includes(needle)) : provinces
  return (
    <View style={styles.field}>
      <AppText weight="medium" style={styles.label}>
        {label}
      </AppText>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={`${label}: ${selected?.name ?? 'seçilmedi'}`}
        onPress={() => setOpen(true)}
        style={[styles.picker, error ? styles.pickerError : null]}
      >
        <AppText style={selected ? styles.pickerText : styles.placeholder}>{selected?.name ?? 'İl seçin'}</AppText>
        <ChevronDown size={18} color={colors.textMuted} />
      </Pressable>
      {error ? <AppText style={styles.error}>{error}</AppText> : null}
      {open ? (
        <Dialog title={label} onClose={() => setOpen(false)}>
          <TextField label="İl ara" value={search} onChangeText={setSearch} autoCorrect={false} />
          <ScrollView style={styles.list} keyboardShouldPersistTaps="handled">
            {value ? (
              <Pressable accessibilityRole="button" style={styles.option} onPress={() => { onChange(''); setOpen(false) }}>
                <AppText style={styles.placeholder}>Seçimi kaldır</AppText>
              </Pressable>
            ) : null}
            {matches.map((p) => (
              <Pressable
                key={p.code}
                accessibilityRole="button"
                accessibilityLabel={p.name}
                style={styles.option}
                onPress={() => {
                  onChange(String(p.code))
                  setSearch('')
                  setOpen(false)
                }}
              >
                <AppText weight={String(p.code) === value ? 'semibold' : 'regular'}>{p.name}</AppText>
              </Pressable>
            ))}
          </ScrollView>
          <Button title="Kapat" variant="secondary" onPress={() => setOpen(false)} />
        </Dialog>
      ) : null}
    </View>
  )
}

// ---- Salt okunur görünüm (danışman) ----

function Item({ label, children }: { label: string; children: ReactNode }) {
  const empty = children === null || children === undefined || children === ''
  return (
    <View style={styles.item}>
      <AppText style={styles.itemLabel}>{label}</AppText>
      <AppText style={styles.itemValue}>{empty ? '—' : children}</AppText>
    </View>
  )
}

/** Açılıp kapanan bölüm: sağlık gibi özel nitelikli bilgiler ancak açıkça istenince görünür. */
function Section({ title, children }: { title: string; children: ReactNode }) {
  const [open, setOpen] = useState(false)
  const Icon = open ? ChevronDown : ChevronRight
  return (
    <View style={styles.section}>
      <Pressable
        accessibilityRole="button"
        accessibilityState={{ expanded: open }}
        accessibilityLabel={title}
        onPress={() => setOpen(!open)}
        style={styles.sectionHeader}
      >
        <AppText weight="semibold" style={styles.sectionTitle}>
          {title}
        </AppText>
        <Icon size={18} color={colors.textMuted} />
      </Pressable>
      {open ? <View style={styles.sectionBody}>{children}</View> : null}
    </View>
  )
}

function label<T extends string>(labels: Record<T, string>, value: T | null | undefined): string | null {
  return value ? labels[value] : null
}

function ParentItems({ parent }: { parent: ParentInfo | null | undefined }) {
  return (
    <>
      <Item label="Adı soyadı">{parent?.fullName}</Item>
      <Item label="Hayatta mı?">
        {parent?.isAlive === false ? `Hayır${parent.deathYear ? ` (vefat ${parent.deathYear})` : ''}` : yesNo(parent?.isAlive)}
      </Item>
      <Item label="Öğrenim durumu">{label(educationLevelLabels, parent?.education)}</Item>
      {parent?.isAlive ? (
        <>
          <Item label="Telefonu">{parent.phone}</Item>
          <Item label="Çalışma durumu">{label(employmentStatusLabels, parent.employment)}</Item>
          <Item label="Mesleği">{parent.occupation}</Item>
          <Item label="Aylık geliri">{parent.monthlyIncome === null ? null : formatAmount(parent.monthlyIncome)}</Item>
        </>
      ) : null}
    </>
  )
}

/** Burs ve kredi satırları, salt okunur (danışman). Burs/kredi ayrımı rozette metinle. */
export function ScholarshipList({ items }: { items: ScholarshipItem[] }) {
  if (items.length === 0) return <EmptyText>Burs veya kredi satırı yok.</EmptyText>
  return (
    <View style={styles.sectionBody} testID="scholarship-list">
      {items.map((item) => (
        <View key={item.id} style={styles.scholarshipRow}>
          <View style={styles.flex}>
            <AppText weight="semibold">{item.name}</AppText>
            <AppText style={styles.itemLabel}>{describeScholarship(item)}</AppText>
          </View>
          <Badge tone={item.isRepayable ? 'neutral' : 'info'}>{item.isRepayable ? 'Kredi' : 'Burs'}</Badge>
        </View>
      ))}
    </View>
  )
}

export function InfoFormView({ form }: { form: InfoFormResponse }) {
  const f = form.fields
  if (!f) {
    return (
      <View>
        <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} />
        <EmptyText>Öğrenci formu henüz doldurmadı.</EmptyText>
      </View>
    )
  }
  const priority = [
    f.isMartyrOrVeteranRelative && 'Şehit/gazi yakını',
    f.grewUpInStateCare && 'Devlet korumasında büyüdü',
    f.isNationalAthlete && 'Milli sporcu',
    f.isDisasterVictim && 'Afetzede (son 1 yıl)',
  ].filter((x): x is string => Boolean(x))
  return (
    <View testID="info-form-view">
      <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} />
      <AppText style={styles.meta}>
        İlk gönderim {formatLocalDate(form.submittedAt!)}
        {form.updatedAt ? ` · son güncelleme ${formatLocalDate(form.updatedAt)}` : ''}
      </AppText>
      {priority.length > 0 ? (
        <View style={styles.badges} testID="info-form-priority">
          {priority.map((p) => (
            <Badge key={p} tone="info">
              {p}
            </Badge>
          ))}
        </View>
      ) : null}
      <Section title="Kişisel bilgiler">
        <Item label="Doğum tarihi">{f.birthDate ? formatDate(f.birthDate) : null}</Item>
        <Item label="Doğum yeri">{form.birthProvinceName}</Item>
        <Item label="Cinsiyet">{label(genderLabels, f.gender)}</Item>
        <Item label="Medeni hâl">{label(maritalStatusLabels, f.maritalStatus)}</Item>
        <Item label="Kan grubu">{label(bloodTypeLabels, f.bloodType)}</Item>
        <Item label="Cep telefonu">{f.mobilePhone}</Item>
        <Item label="Kişisel e-posta">{f.personalEmail}</Item>
        <Item label="Kaldığı yer">{label(housingLabels, f.housing)}</Item>
        <Item label="Adresi">{f.currentAddress}</Item>
        <Item label="Mezun olduğu lise">{f.highSchool}</Item>
        <Item label="Yabancı dil">{f.foreignLanguages}</Item>
        <Item label="Hobileri ve becerileri">{f.hobbies}</Item>
      </Section>
      <Section title="Sağlık ve özel durumlar">
        <Item label="Raporlu engel">{f.hasReportedDisability ? `Evet, %${f.disabilityPercentage}` : yesNo(f.hasReportedDisability)}</Item>
        {f.hasReportedDisability ? <Item label="Engel açıklaması">{f.disabilityDescription}</Item> : null}
        <Item label="Raporsuz sağlık sorunu">{yesNo(f.hasUnreportedHealthIssue)}</Item>
        {f.hasUnreportedHealthIssue ? <Item label="Açıklama">{f.unreportedHealthIssueDescription}</Item> : null}
        <Item label="Kronik hastalık / sürekli ilaç">{yesNo(f.hasChronicCondition)}</Item>
        {f.hasChronicCondition ? <Item label="Açıklama">{f.chronicConditionDescription}</Item> : null}
        <Item label="Şehit/gazi yakını">{yesNo(f.isMartyrOrVeteranRelative)}</Item>
        <Item label="Devlet korumasında büyüdü">{yesNo(f.grewUpInStateCare)}</Item>
        <Item label="Milli sporcu">{yesNo(f.isNationalAthlete)}</Item>
        <Item label="Afetzede (son 1 yıl)">{yesNo(f.isDisasterVictim)}</Item>
      </Section>
      <Section title="Anne">
        <ParentItems parent={f.mother} />
      </Section>
      <Section title="Baba">
        <ParentItems parent={f.father} />
      </Section>
      <Section title="Aile ve ekonomik durum">
        <Item label="Anne-babanın durumu">{label(parentsRelationshipLabels, f.parentsRelationship)}</Item>
        <Item label="Ailenin yaşadığı il">{form.familyProvinceName}</Item>
        <Item label="Aile adresi">{f.familyAddress}</Item>
        <Item label="Hanedeki kişi sayısı">{f.householdSize}</Item>
        <Item label="Hanenin aylık geliri">{formatAmount(f.householdMonthlyIncome)}</Item>
        <Item label="Ailenin oturduğu ev">{label(familyHomeLabels, f.familyHome)}</Item>
        <Item label="Gayrimenkul / araç">{`${f.realEstateCount ?? 0} gayrimenkul, ${f.vehicleCount ?? 0} araç`}</Item>
        <Item label="Ailede engelli/bakıma muhtaç birey">{yesNo(f.hasDisabledOrDependentFamilyMember)}</Item>
        {f.hasDisabledOrDependentFamilyMember ? <Item label="Açıklama">{f.disabledOrDependentFamilyMemberDescription}</Item> : null}
        <Item label="Kardeşler">
          {`${f.siblingCount} kardeş · üniversitede ${f.siblingsInUniversity}, lisede ${f.siblingsInHighSchool}, ilköğretimde ${f.siblingsInPrimarySchool}`}
        </Item>
      </Section>
      <Section title="Geliri, bursları ve diğer">
        <Item label="Çalışma durumu">{label(studentEmploymentLabels, f.employment)}</Item>
        {f.employment && f.employment !== 'None' ? <Item label="Aylık geliri">{formatAmount(f.studentMonthlyIncome)}</Item> : null}
        <Item label="Burs veya kredi alıyor mu?">{yesNo(f.receivesScholarship)}</Item>
        <ScholarshipList items={form.scholarships} />
        <Item label="Belirtmek istedikleri">{f.otherNotes}</Item>
      </Section>
    </View>
  )
}

const styles = StyleSheet.create({
  field: { gap: spacing.xs },
  label: { fontSize: fontSizes.md, color: colors.text },
  error: { color: colors.warning, fontSize: fontSizes.sm, marginTop: spacing.xs },
  picker: {
    minHeight: controlHeight,
    paddingHorizontal: spacing.md,
    borderWidth: 1,
    borderColor: colors.borderInput,
    borderRadius: radii.md,
    backgroundColor: colors.surface,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  pickerError: { borderColor: colors.warning },
  pickerText: { fontSize: fontSizes.lg, color: colors.text },
  placeholder: { fontSize: fontSizes.lg, color: colors.textMuted },
  list: { maxHeight: 320, marginVertical: spacing.sm },
  option: { minHeight: 44, justifyContent: 'center', borderBottomWidth: 1, borderBottomColor: colors.border },
  meta: { fontSize: fontSizes.sm, color: colors.textMuted, marginBottom: spacing.sm },
  badges: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, marginBottom: spacing.sm },
  section: { borderTopWidth: 1, borderTopColor: colors.border },
  sectionHeader: { minHeight: 44, flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  sectionTitle: { fontSize: fontSizes.lg, color: colors.text },
  sectionBody: { gap: spacing.sm, paddingBottom: spacing.md },
  item: { gap: 2 },
  itemLabel: { fontSize: fontSizes.sm, color: colors.textMuted },
  itemValue: { fontSize: fontSizes.md, color: colors.text },
  flex: { flex: 1 },
  scholarshipRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.sm,
    padding: spacing.md,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.md,
  },
})
