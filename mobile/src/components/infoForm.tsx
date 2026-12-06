import { useMutation } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { ChevronDown, ChevronRight } from 'lucide-react-native'
import { openInfoFormPdf } from '../api/infoForms'
import type { InfoFormResponse, InfoFormStatus, MissingField, ParentInfo, ProvinceItem, ScholarshipItem } from '../api/types'
import { errorText } from '../hooks/mutations'
import { formatDate, formatLocalDate } from '../lib/format'
import {
  bloodTypeLabels,
  describeScholarship,
  educationLevelLabels,
  familyHomeLabels,
  formatAmount,
  housingLabels,
  infoFormStatusLabels,
  infoFormSteps,
  parentsRelationshipLabels,
  studentEmploymentLabels,
  yesNo,
} from '../lib/infoForm'
import { colors, controlHeight, fontSizes, radii, spacing } from '../theme'
import { Badge, ChipGroup, Dialog, EmptyText } from './kit'
import { StudentPhotoView } from './photo'
import { Alert, AppText, Button, TextField } from './ui'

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

/**
 * Bilgi formunu fakülte formu (TF-ÖİŞL-13) düzeninde PDF olarak açar (6.1); PDF sunucuda üretilir, telefonun
 * "Birlikte aç / Paylaş" sayfasıyla gösterilir. studentId yoksa öğrencinin kendi formu.
 */
export function InfoFormPdfButton({ studentId }: { studentId?: number }) {
  const open = useMutation({ mutationFn: () => openInfoFormPdf(studentId) })
  return (
    <View style={styles.field}>
      <Button title="PDF indir" variant="secondary" onPress={() => open.mutate()} loading={open.isPending} />
      {open.isError ? <Alert>{errorText(open.error, 'PDF açılamadı.')}</Alert> : null}
    </View>
  )
}

// ---- Formun durumu ve doluluğu (8.2) ----

/** "Gönderildi" (yeşil), "Taslak · %70" (turuncu), "Açılmadı" (gri); renk tek başına anlam taşımaz, metin durumu söyler. */
export function FormStatusBadge({ status, percent }: { status: InfoFormStatus; percent?: number | null }) {
  if (status === 'Submitted') return <Badge tone="success">{infoFormStatusLabels.Submitted}</Badge>
  if (status === 'Draft') {
    return <Badge tone="warning">{percent === null || percent === undefined ? 'Taslak' : `Taslak · %${percent}`}</Badge>
  }
  return <Badge tone="neutral">{infoFormStatusLabels.NotStarted}</Badge>
}

/** Doluluk çubuğu: zorunlu alanların yüzde kaçı dolu (sunucu hesaplar). */
export function FormProgressBar({ percent }: { percent: number }) {
  return (
    <View style={styles.progressRow}>
      <View
        style={styles.progress}
        accessibilityRole="progressbar"
        accessibilityLabel="Form doluluğu"
        accessibilityValue={{ min: 0, max: 100, now: percent }}
      >
        <View style={[styles.progressBar, percent === 100 ? styles.progressDone : null, { width: `${percent}%` }]} />
      </View>
      <AppText weight="semibold" style={styles.progressText}>{`%${percent} dolu`}</AppText>
    </View>
  )
}

/** Eksik zorunlu alanlar, adımlarına göre; onGo verilirse her adımın yanında "Bu adıma git". */
export function MissingList({ missing, onGo }: { missing: MissingField[]; onGo?: (step: number) => void }) {
  const steps = [...new Set(missing.map((m) => m.step))].sort((a, b) => a - b)
  return (
    <View style={styles.sectionBody} testID="missing-fields">
      {steps.map((n) => (
        <View key={n} style={styles.item}>
          <AppText weight="semibold">{`${n}. ${infoFormSteps[n - 1]}`}</AppText>
          <AppText style={styles.missingFields}>
            {missing
              .filter((m) => m.step === n)
              .map((m) => m.label)
              .join(', ')}
          </AppText>
          {onGo ? <Button title="Bu adıma git" variant="secondary" onPress={() => onGo(n)} /> : null}
        </View>
      ))}
    </View>
  )
}

/** Danışman ve bölüm başkanı için: durum, doluluk ve (açılır) eksik alanlar. */
function FormProgressSummary({ form }: { form: InfoFormResponse }) {
  return (
    <View style={styles.summary}>
      <View style={styles.badges}>
        <FormStatusBadge status={form.status} percent={form.completion.percent} />
      </View>
      <FormProgressBar percent={form.completion.percent} />
      {form.completion.missing.length > 0 ? (
        <Section title={`Eksik zorunlu alanlar (${form.completion.missing.length})`}>
          <MissingList missing={form.completion.missing} />
        </Section>
      ) : null}
    </View>
  )
}

/** Evet/hayır sorusunun gösterimi: cevaplanmamışsa (taslak) boş ("—"). */
function answer(value: boolean | null | undefined, yes: string, no = 'Yok'): string | null {
  return value === true ? yes : value === false ? no : null
}

const count = (value: number | null | undefined) => (value === null || value === undefined ? '—' : String(value))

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
      {parent?.isAlive ? (
        <>
          <Item label="Cep tel no">{parent.phone}</Item>
          <Item label="Mesleği">{parent.occupation}</Item>
          <Item label="Sosyal güvence">{parent.hasSocialSecurity === null ? null : parent.hasSocialSecurity ? 'Var' : 'Yok'}</Item>
          <Item label="İş yerinin adı">{parent.workplace}</Item>
          <Item label="Aylık geliri">{parent.monthlyIncome === null ? null : formatAmount(parent.monthlyIncome)}</Item>
        </>
      ) : null}
      <Item label="Öğrenim durumu">{label(educationLevelLabels, parent?.education)}</Item>
      <Item label="Hayatta olma durumu">
        {parent?.isAlive === false ? `Vefat etti${parent.deathYear ? ` (${parent.deathYear})` : ''}` : parent?.isAlive ? 'Sağ' : null}
      </Item>
    </>
  )
}

/** "Anne, kardeş (açıklama)" */
function disabledMembers(f: NonNullable<InfoFormResponse['fields']>): string | null {
  if (f.hasDisabledFamilyMember === null) return null
  if (!f.hasDisabledFamilyMember) return 'Yok'
  return [
    f.disabledFamilyMemberIsMother && 'Anne',
    f.disabledFamilyMemberIsFather && 'Baba',
    f.disabledFamilyMemberIsSibling && `Kardeş${f.disabledSiblingDescription ? ` (${f.disabledSiblingDescription})` : ''}`,
  ]
    .filter(Boolean)
    .join(', ')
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
        <FormProgressSummary form={form} />
        <EmptyText>Öğrenci formu henüz açmadı.</EmptyText>
      </View>
    )
  }
  const priority = [
    f.isMartyrOrVeteranRelative && 'Şehit veya gazi çocuğu',
    f.grewUpInStateCare && 'Yetiştirme yurdunda kaldı',
    f.isNationalAthlete && 'Milli sporcu',
    f.isDisasterVictim && 'Afetzede (son 1 yıl)',
  ].filter((x): x is string => Boolean(x))
  return (
    <View testID="info-form-view">
      <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} />
      <FormProgressSummary form={form} />
      {form.status === 'Draft' ? (
        <Alert variant="info">Taslak — öğrenci henüz göndermedi. Değerler değişebilir; burs puanı ve PDF gönderildikten sonra oluşur.</Alert>
      ) : null}
      <AppText style={styles.meta}>
        {form.submittedAt ? `İlk gönderim ${formatLocalDate(form.submittedAt)}` : 'Taslak'}
        {form.updatedAt ? ` · son ${form.submittedAt ? 'güncelleme' : 'kayıt'} ${formatLocalDate(form.updatedAt)}` : ''}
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
      <Section title="Kimlik, iletişim ve adres">
        <Item label="T.C. kimlik no">{f.nationalId}</Item>
        <Item label="Kan grubu">{label(bloodTypeLabels, f.bloodType)}</Item>
        <Item label="Cep tel no">{f.mobilePhone}</Item>
        <Item label="E-posta">{f.personalEmail}</Item>
        <Item label="Doğum yeri / tarihi">
          {[form.birthProvinceName, f.birthDate ? formatDate(f.birthDate) : null].filter(Boolean).join(' / ')}
        </Item>
        <Item label="Uyruğu">{f.nationality}</Item>
        <Item label="Kaldığı yer">{f.housing === 'Other' ? `Diğer: ${f.housingOtherDescription ?? ''}` : label(housingLabels, f.housing)}</Item>
        <Item label="Önceki mezun olduğu okul">{f.highSchool}</Item>
        <Item label="Ailesinin adresi ve telefonu">
          {[f.familyAddress, form.familyProvinceName, f.familyPhone ? `Tel: ${f.familyPhone}` : null].filter(Boolean).join(' · ')}
        </Item>
      </Section>
      <Section title="Sağlık ve özel durumlar">
        <Item label="Engel durumu">
          {answer(f.hasReportedDisability, `%${f.disabilityPercentage ?? '—'}${f.disabilityDescription ? ` ${f.disabilityDescription}` : ''}`)}
        </Item>
        <Item label="Kronik hastalık">{answer(f.hasChronicCondition, `Var: ${f.chronicConditionDescription ?? ''}`)}</Item>
        <Item label="Şehit veya gazi çocuğu">{yesNo(f.isMartyrOrVeteranRelative)}</Item>
        <Item label="Yetiştirme yurdunda kaldı">{yesNo(f.grewUpInStateCare)}</Item>
      </Section>
      <Section title="Anne">
        <ParentItems parent={f.mother} />
      </Section>
      <Section title="Baba">
        <ParentItems parent={f.father} />
      </Section>
      <Section title="Aile">
        <Item label="Anne-baba birlikte mi?">{label(parentsRelationshipLabels, f.parentsRelationship)}</Item>
        <Item label="Ailede engelli birey">{disabledMembers(f)}</Item>
        <Item label="Ailenin ortalama aylık geliri">{formatAmount(f.householdMonthlyIncome)}</Item>
        <Item label="Ailenin oturduğu ev">{label(familyHomeLabels, f.familyHome)}</Item>
        <Item label="Ailenin sahip olduğu">
          {[f.ownsSummerHouse && 'Yazlık ev', f.ownsShop && 'Dükkân', f.ownsRentalHouse && 'Kira getiren ev', f.ownsCar && 'Araba']
            .filter(Boolean)
            .join(', ') || 'Hiçbiri'}
        </Item>
        <Item label="Kardeşler">
          {`Toplam ${count(f.siblingCount)} · okul öncesi/ilköğretim/ortaokul ${count(f.siblingsInPrimarySchool)}, ` +
            `lise ${count(f.siblingsInHighSchool)}, üniversite kent içi ${count(f.siblingsInUniversityInCity)}, ` +
            `kent dışı ${count(f.siblingsInUniversityOutOfCity)}`}
        </Item>
      </Section>
      <Section title="Burs değerlendirme bilgileri">
        <Item label="Burs veya kredi alıyor mu?">{yesNo(f.receivesScholarship)}</Item>
        <ScholarshipList items={form.scholarships} />
        <Item label="Çalışma durumu">{label(studentEmploymentLabels, f.employment)}</Item>
        {f.employment && f.employment !== 'None' ? <Item label="Aylık geliri">{formatAmount(f.studentMonthlyIncome)}</Item> : null}
        <Item label="Hanedeki kişi sayısı">{f.householdSize}</Item>
        <Item label="Gayrimenkul / araç">{`${count(f.realEstateCount)} gayrimenkul, ${count(f.vehicleCount)} araç`}</Item>
        <Item label="Raporsuz sağlık sorunu">{answer(f.hasUnreportedHealthIssue, `Var: ${f.unreportedHealthIssueDescription ?? ''}`)}</Item>
        <Item label="Milli sporcu">{yesNo(f.isNationalAthlete)}</Item>
        <Item label="Afetzede (son 1 yıl)">{yesNo(f.isDisasterVictim)}</Item>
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
  summary: { gap: spacing.sm, marginBottom: spacing.sm },
  progressRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  progress: { flex: 1, height: 8, borderRadius: 4, backgroundColor: colors.border, overflow: 'hidden' },
  progressBar: { height: '100%', backgroundColor: colors.warning },
  progressDone: { backgroundColor: colors.success },
  progressText: { fontSize: fontSizes.sm, color: colors.textMuted },
  missingFields: { fontSize: fontSizes.sm, color: colors.warning },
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
