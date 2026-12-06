import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { ApiError } from '../../api/client'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse, ProvinceItem } from '../../api/types'
import {
  choices,
  ChoiceField,
  FormProgressBar,
  FormStatusBadge,
  InfoFormPdfButton,
  MissingList,
  ProvinceField,
  YesNoField,
} from '../../components/infoForm'
import { Card, Checkbox, DateField, SubTitle, TextArea } from '../../components/kit'
import { StudentPhotoSection } from '../../components/photo'
import { ScholarshipsEditor } from '../../components/scholarships'
import { Alert, AppText, Button, Loading, Screen, TextField } from '../../components/ui'
import { errorText } from '../../hooks/mutations'
import { formatLocalDate } from '../../lib/format'
import {
  bloodTypeLabels,
  educationLevelLabels,
  familyHomeLabels,
  housingLabels,
  infoFormStatusLabels,
  infoFormSteps,
  parentsRelationshipLabels,
  stepOfKey,
  studentEmploymentLabels,
  summaryStep,
  toDraft,
  toRequest,
  validateFormat,
  validateSubmit,
  type InfoFormDraft,
  type ParentDraft,
} from '../../lib/infoForm'
import { colors, fontSizes, radii, spacing } from '../../theme'

type Message = 'draft' | 'submitted' | null

/**
 * Öğrenci bilgi formu, adım adım (8.2; web'deki StudentInfoFormPage). Adımlar: 1 kimlik ve iletişim, 2 adres/sağlık/özel
 * durumlar, 3 anne-baba, 4 aile ve ekonomik durum, 5 burs değerlendirme, 6 özet ve gönder. Taslakta her "Kaydet ve devam et"
 * formu taslak olarak kaydeder; zorunlu alanlar ve doluluk yüzdesi sunucudan gelir, "Formu gönder" %100'de açılır.
 * Gönderilmiş form taslağa düşmez: adımlar arasında kaydetmeden geçilir, değişiklikler son adımda gönderilir.
 */
export default function InfoFormScreen() {
  const query = useQuery({ queryKey: ['info-form', 'mine'], queryFn: infoFormsApi.getMine })
  const provinces = useQuery({ queryKey: ['provinces'], queryFn: infoFormsApi.provinces, staleTime: Infinity })
  // Kayıttan sonra form yeniden kurulur; adım ve mesaj kaybolmasın diye burada tutulur
  const [step, setStep] = useState(1)
  const [message, setMessage] = useState<Message>(null)

  if (query.isPending || provinces.isPending) return <Loading label="Bilgi formu yükleniyor" />
  if (query.isError || provinces.isError) {
    return (
      <Screen inTabs>
        <Alert>{errorText(query.error ?? provinces.error, 'Bilgi formu yüklenemedi.')}</Alert>
        <Button title="Tekrar dene" variant="secondary" onPress={() => void Promise.all([query.refetch(), provinces.refetch()])} />
      </Screen>
    )
  }
  return (
    <Editor
      key={query.data.updatedAt ?? query.data.submittedAt ?? 'new'}
      saved={query.data}
      provinces={provinces.data}
      step={step}
      setStep={setStep}
      message={message}
      setMessage={setMessage}
    />
  )
}

function Editor({
  saved,
  provinces,
  step,
  setStep,
  message,
  setMessage,
}: {
  saved: InfoFormResponse
  provinces: ProvinceItem[]
  step: number
  setStep: (step: number) => void
  message: Message
  setMessage: (message: Message) => void
}) {
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<InfoFormDraft>(() => toDraft(saved.fields))
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [dirty, setDirty] = useState(false)
  const isSubmitted = saved.status === 'Submitted'

  const onFieldErrors = (error: Error) => {
    if (error instanceof ApiError && error.fieldErrors) setErrors(error.fieldErrors)
  }
  const saveDraft = useMutation({
    mutationFn: (_target: number) => infoFormsApi.saveDraft({ fields: toRequest(draft).fields }),
    onSuccess: (data, target) => {
      setErrors({})
      setMessage('draft')
      setStep(target)
      queryClient.setQueryData(['info-form', 'mine'], data)
    },
    onError: onFieldErrors,
  })
  const submit = useMutation({
    mutationFn: () => infoFormsApi.submit(toRequest(draft)),
    onSuccess: (data) => {
      setErrors({})
      setMessage('submitted')
      queryClient.setQueryData(['info-form', 'mine'], data)
    },
    onError: onFieldErrors,
  })

  const change = (update: (current: InfoFormDraft) => InfoFormDraft) => {
    setDraft(update)
    setDirty(true)
    setMessage(null)
  }
  const set = (key: keyof InfoFormDraft, value: string) => change((current) => ({ ...current, [key]: value }))
  const setParent = (parent: 'mother' | 'father', key: keyof ParentDraft, value: string) =>
    change((current) => ({ ...current, [parent]: { ...current[parent], [key]: value } }))

  /** Başka adıma geçer; taslakta önce (değişiklik varsa) kaydeder. Biçim hatası varsa adımda kalır. */
  const go = (target: number) => {
    const found = validateFormat(draft)
    setErrors(found)
    if (Object.keys(found).length > 0) return
    if (isSubmitted || !dirty) {
      setStep(target)
      return
    }
    saveDraft.mutate(target)
  }
  const send = () => {
    const found = validateSubmit(draft, saved.scholarships.length)
    setErrors(found)
    if (Object.keys(found).length === 0) submit.mutate()
  }

  const text = (key: keyof InfoFormDraft, label: string, numeric?: 'number-pad' | 'decimal-pad' | 'phone-pad' | 'email-address') => (
    <TextField
      label={label}
      value={draft[key] as string}
      onChangeText={(v) => set(key, v)}
      error={errors[key]}
      keyboardType={numeric}
      autoCapitalize={numeric === 'email-address' ? 'none' : undefined}
    />
  )
  const choice = (key: keyof InfoFormDraft, label: string, labels: Record<string, string>) => (
    <ChoiceField label={label} options={choices(labels)} value={draft[key] as string} onChange={(v) => set(key, v)} error={errors[key]} />
  )
  const yesNo = (key: keyof InfoFormDraft, label: string) => (
    <YesNoField label={label} value={draft[key] as string} onChange={(v) => set(key, v)} error={errors[key]} />
  )
  const area = (key: keyof InfoFormDraft, label: string, maxLength: number) => (
    <TextArea label={label} value={draft[key] as string} maxLength={maxLength} onChangeText={(v) => set(key, v)} error={errors[key]} />
  )
  // Formdaki işaret kutuları: işaretli = 'true', boş = ''
  const check = (key: keyof InfoFormDraft, label: string) => (
    <Checkbox label={label} checked={draft[key] === 'true'} onChange={(checked) => set(key, checked ? 'true' : '')} />
  )

  const errorKeys = Object.keys(errors)
  const errorSteps = [...new Set(errorKeys.map(stepOfKey))].sort((a, b) => a - b)
  const busy = saveDraft.isPending || submit.isPending
  const failed = [saveDraft, submit].find((m) => m.isError && !(m.error instanceof ApiError && m.error.fieldErrors))
  const missingByStep = (n: number) => saved.completion.missing.filter((m) => m.step === n)

  const stepContent: Record<number, ReactNode> = {
    1: (
      <>
        <StudentPhotoSection uploadedAt={saved.photoUploadedAt} />
        <Card title={infoFormSteps[0]}>
          <View style={styles.stack}>
            <AppText style={styles.note}>
              Fakültenin "Öğrenci Bilgi Formu" (TF-ÖİŞL-13) ile aynıdır. Adınız, numaranız, bölümünüz, öğretim türünüz ve GANO'nuz
              OBİS'ten alınır.
            </AppText>
            <TextField
              label="T.C. kimlik no"
              value={draft.nationalId}
              onChangeText={(v) => set('nationalId', v)}
              error={errors.nationalId}
              keyboardType="number-pad"
              maxLength={11}
            />
            {choice('bloodType', 'Kan grubu', bloodTypeLabels)}
            {text('mobilePhone', 'Cep tel no *', 'phone-pad')}
            {text('personalEmail', 'E-posta *', 'email-address')}
            <ProvinceField
              label="Doğum yeri (il) *"
              provinces={provinces}
              value={draft.birthProvinceCode}
              onChange={(v) => set('birthProvinceCode', v)}
              error={errors.birthProvinceCode}
            />
            <DateField label="Doğum tarihi *" value={draft.birthDate} onChange={(v) => set('birthDate', v)} quick={[]} error={errors.birthDate} />
            {text('nationality', 'Uyruğu')}
          </View>
        </Card>
      </>
    ),
    2: (
      <Card title={infoFormSteps[1]}>
        <View style={styles.stack}>
          <SubTitle>Adres</SubTitle>
          {choice('housing', 'Kaldığınız yer *', housingLabels)}
          {draft.housing === 'Other' ? text('housingOtherDescription', 'Diğer: kaldığınız yer *') : null}
          {area('familyAddress', 'Ailenizin halen oturmakta olduğu ev adresi', 500)}
          <ProvinceField
            label="Ailenizin yaşadığı il *"
            provinces={provinces}
            value={draft.familyProvinceCode}
            onChange={(v) => set('familyProvinceCode', v)}
            error={errors.familyProvinceCode}
          />
          {text('familyPhone', 'Ailenizin telefon numarası *', 'phone-pad')}
          {text('highSchool', 'Önceki mezun olduğunuz okul')}
          <SubTitle>Sağlık ve özel durumlar</SubTitle>
          <AppText style={styles.note}>Bu bölüm özel nitelikli kişisel veri içerir; yalnızca danışmanınız ve bölüm başkanınız görür.</AppText>
          {yesNo('hasReportedDisability', 'Engel durumu: raporlu bir engeliniz var mı? *')}
          {draft.hasReportedDisability === 'true' ? (
            <>
              {text('disabilityPercentage', 'Engel oranı (%) *', 'number-pad')}
              {text('disabilityDescription', 'Engel türü')}
            </>
          ) : null}
          {yesNo('hasChronicCondition', 'Kronik hastalığınız var mı? *')}
          {draft.hasChronicCondition === 'true' ? area('chronicConditionDescription', 'Kronik hastalık', 500) : null}
          {yesNo('isMartyrOrVeteranRelative', 'Şehit veya gazi çocuğu musunuz? *')}
          {yesNo('grewUpInStateCare', 'Yetiştirme yurdunda kaldınız mı? *')}
        </View>
      </Card>
    ),
    3: (
      <>
        <ParentCard title="Anne" prefix="mother" parent={draft.mother} errors={errors} onChange={setParent} />
        <ParentCard title="Baba" prefix="father" parent={draft.father} errors={errors} onChange={setParent} />
        {draft.mother.isAlive === 'true' && draft.father.isAlive === 'true' ? (
          <Card>{choice('parentsRelationship', 'Anne-baba birlikte mi yaşıyor? *', parentsRelationshipLabels)}</Card>
        ) : null}
      </>
    ),
    4: (
      <Card title={infoFormSteps[3]}>
        <View style={styles.stack}>
          {text('householdMonthlyIncome', 'Ailenizin ortalama aylık geliri (TL) *', 'decimal-pad')}
          {choice('familyHome', 'Ailenizin oturduğu ev *', familyHomeLabels)}
          {yesNo('hasDisabledFamilyMember', 'Ailede engelli birey var mı? *')}
          {draft.hasDisabledFamilyMember === 'true' ? (
            <>
              <SubTitle>Kim? *</SubTitle>
              {check('disabledFamilyMemberIsMother', 'Anne')}
              {check('disabledFamilyMemberIsFather', 'Baba')}
              {check('disabledFamilyMemberIsSibling', 'Kardeş')}
              {draft.disabledFamilyMemberIsSibling === 'true' ? text('disabledSiblingDescription', 'Kardeş: açıklama') : null}
            </>
          ) : null}
          <SubTitle>Ailenizin sahip olduğu (hisseli ya da bütün)</SubTitle>
          {check('ownsSummerHouse', 'Yazlık ev')}
          {check('ownsShop', 'Dükkân')}
          {check('ownsRentalHouse', 'Kira getiren ev')}
          {check('ownsCar', 'Araba')}
          <SubTitle>Kardeş sayısı</SubTitle>
          {text('siblingsInPrimarySchool', 'Okul öncesi, ilköğretim ve ortaokulda okuyan *', 'number-pad')}
          {text('siblingsInHighSchool', 'Lise ve açık öğretimde okuyan *', 'number-pad')}
          {text('siblingsInUniversityInCity', 'Üniversitede (kent içi) okuyan *', 'number-pad')}
          {text('siblingsInUniversityOutOfCity', 'Üniversitede (kent dışı) okuyan *', 'number-pad')}
          {text('siblingCount', 'Toplam kardeş sayısı *', 'number-pad')}
        </View>
      </Card>
    ),
    5: (
      <Card title={infoFormSteps[4]}>
        <View style={styles.stack}>
          <AppText style={styles.note}>
            Burs puanınız bu bilgilerle hesaplanır. Burs, kredi ve çalışma bilgileri fakülte formunun son satırlarına da yazılır.
          </AppText>
          {yesNo('receivesScholarship', 'Burs veya öğrenim kredisi alıyor musunuz? *')}
          {draft.receivesScholarship === 'true' || saved.scholarships.length > 0 ? <ScholarshipsEditor items={saved.scholarships} /> : null}
          {choice('employment', 'Çalışıyor musunuz? *', studentEmploymentLabels)}
          {draft.employment && draft.employment !== 'None' ? text('studentMonthlyIncome', 'Aylık geliriniz (TL) *', 'decimal-pad') : null}
          {text('householdSize', 'Hanede yaşayan kişi sayısı (siz dahil) *', 'number-pad')}
          {text('realEstateCount', 'Oturulan ev dışındaki gayrimenkul sayısı *', 'number-pad')}
          {text('vehicleCount', 'Ailenin araç sayısı *', 'number-pad')}
          {yesNo('hasUnreportedHealthIssue', 'Raporu olmayan bir sağlık sorununuz var mı? *')}
          {draft.hasUnreportedHealthIssue === 'true' ? area('unreportedHealthIssueDescription', 'Açıklama', 500) : null}
          {yesNo('isNationalAthlete', 'Milli sporcu musunuz? *')}
          {yesNo('isDisasterVictim', 'Son bir yıl içinde afetzede oldunuz mu? *')}
        </View>
      </Card>
    ),
  }

  const errorSummary =
    errorKeys.length > 0 ? (
      <Alert>
        {`Formda düzeltilmesi gereken ${errorKeys.length} alan var.` +
          (errorSteps.some((n) => n !== step)
            ? ` Hatalı adımlar: ${errorSteps.map((n) => `${n}. ${infoFormSteps[n - 1]}`).join(', ')}.`
            : ' Hatalar ilgili alanların altında gösteriliyor.')}
      </Alert>
    ) : null

  return (
    // Adım değişince ekran baştan kurulur: yeni adım en üstten açılır
    <Screen inTabs key={step}>
      <AppText style={styles.intro}>
        {isSubmitted
          ? `İlk gönderim ${formatLocalDate(saved.submittedAt!)}${saved.updatedAt ? ` · son güncelleme ${formatLocalDate(saved.updatedAt)}` : ''}`
          : 'Formu adım adım doldurun; her adımda taslak olarak kaydedilir. * işaretli alanlar zorunludur.'}
      </AppText>
      <View style={styles.progressHeader}>
        <FormStatusBadge status={saved.status} percent={saved.completion.percent} />
        <FormProgressBar percent={saved.completion.percent} />
      </View>

      <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.steps}>
        {infoFormSteps.map((title, index) => {
          const n = index + 1
          const missing = n === summaryStep ? [] : missingByStep(n)
          const hasErrors = errorSteps.includes(n)
          const state =
            n === summaryStep
              ? infoFormStatusLabels[saved.status]
              : hasErrors
                ? 'Hatalı'
                : missing.length > 0
                  ? `${missing.length} eksik`
                  : 'Tamam'
          const warn = n !== summaryStep && (hasErrors || missing.length > 0)
          const done = n === summaryStep ? isSubmitted : !warn
          return (
            <Pressable
              key={title}
              accessibilityRole="button"
              accessibilityLabel={`${n}. ${title}: ${state}`}
              accessibilityState={{ selected: n === step, disabled: busy }}
              disabled={busy}
              onPress={() => (n === step ? undefined : go(n))}
              style={[styles.step, n === step ? styles.stepCurrent : null]}
            >
              <AppText weight="semibold" style={styles.stepTitle}>{`${n}. ${title}`}</AppText>
              <AppText weight="semibold" style={[styles.stepState, warn ? styles.stepMissing : done ? styles.stepDone : null]}>
                {state}
              </AppText>
            </Pressable>
          )
        })}
      </ScrollView>

      {message === 'draft' ? <Alert variant="info">Taslak kaydedildi. Formu son adımda gönderebilirsiniz.</Alert> : null}
      {message === 'submitted' ? (
        <Alert variant="info">Formunuz gönderildi. Danışmanınız ve bölüm başkanınız güncel bilgileri görebilir.</Alert>
      ) : null}
      {errorSummary}
      {failed ? <Alert>{errorText(failed.error, 'Form kaydedilemedi.')}</Alert> : null}

      {step < summaryStep ? (
        <>
          {stepContent[step]}
          <View style={styles.actions}>
            {step > 1 ? <Button title="Geri" variant="secondary" onPress={() => go(step - 1)} disabled={busy} /> : null}
            <Button
              title={isSubmitted ? 'Devam et' : 'Kaydet ve devam et'}
              onPress={() => go(step + 1)}
              loading={saveDraft.isPending}
              disabled={busy}
            />
          </View>
        </>
      ) : (
        <>
          <Card title="Özet">
            <View style={styles.stack}>
              {isSubmitted ? <InfoFormPdfButton /> : null}
              {saved.completion.missing.length === 0 ? (
                <AppText>Tüm zorunlu alanlar dolu.</AppText>
              ) : (
                <>
                  <AppText style={styles.note}>{`Göndermek için ${saved.completion.missing.length} zorunlu alanı doldurun:`}</AppText>
                  <MissingList missing={saved.completion.missing} onGo={go} />
                </>
              )}
              {isSubmitted && dirty ? <AppText style={styles.note}>Yaptığınız değişiklikler "Değişiklikleri gönder" ile kaydedilir.</AppText> : null}
            </View>
          </Card>
          <Checkbox
            label="Yukarıda yer alan bilgilerin tarafımdan doğru ve eksiksiz olarak doldurulduğunu beyan ederim. *"
            checked={draft.declarationAccepted}
            onChange={(checked) => {
              setDraft((current) => ({ ...current, declarationAccepted: checked }))
              setMessage(null)
            }}
          />
          {errors.declarationAccepted ? <AppText style={styles.error}>{errors.declarationAccepted}</AppText> : null}
          {errorSteps
            .filter((n) => n !== summaryStep)
            .map((n) => (
              <Button key={n} title={`${n}. adımdaki hataya git`} variant="secondary" onPress={() => setStep(n)} />
            ))}
          <View style={styles.actions}>
            <Button title="Geri" variant="secondary" onPress={() => go(summaryStep - 1)} disabled={busy} />
            <Button
              title={isSubmitted ? 'Değişiklikleri gönder' : 'Formu gönder'}
              onPress={send}
              loading={submit.isPending}
              disabled={busy || (!isSubmitted && saved.completion.percent < 100)}
            />
          </View>
        </>
      )}
    </Screen>
  )
}

function ParentCard({
  title,
  prefix,
  parent,
  errors,
  onChange,
}: {
  title: string
  prefix: 'mother' | 'father'
  parent: ParentDraft
  errors: Record<string, string>
  onChange: (parent: 'mother' | 'father', key: keyof ParentDraft, value: string) => void
}) {
  const field = (key: keyof ParentDraft, label: string, keyboardType?: 'number-pad' | 'decimal-pad' | 'phone-pad') => (
    <TextField
      label={`${label}`}
      accessibilityLabel={`${title}: ${label}`}
      value={parent[key]}
      onChangeText={(v) => onChange(prefix, key, v)}
      error={errors[`${prefix}.${key}`]}
      keyboardType={keyboardType}
    />
  )
  return (
    <Card title={title}>
      <View style={styles.stack}>
        {field('fullName', 'Adı soyadı')}
        <YesNoField
          label={`${title}: hayatta mı? *`}
          value={parent.isAlive}
          onChange={(v) => onChange(prefix, 'isAlive', v)}
          error={errors[`${prefix}.isAlive`]}
        />
        {parent.isAlive === 'false' ? field('deathYear', 'Vefat yılı', 'number-pad') : null}
        {parent.isAlive === 'true' ? (
          <>
            {field('phone', 'Cep tel no', 'phone-pad')}
            {field('occupation', 'Mesleği')}
            <YesNoField
              label={`${title}: sosyal güvencesi var mı?`}
              value={parent.hasSocialSecurity}
              onChange={(v) => onChange(prefix, 'hasSocialSecurity', v)}
              error={errors[`${prefix}.hasSocialSecurity`]}
            />
            {field('workplace', 'İş yerinin adı')}
            {field('monthlyIncome', 'Aylık geliri (TL)', 'decimal-pad')}
          </>
        ) : null}
        <ChoiceField
          label={`${title}: öğrenim durumu`}
          options={choices(educationLevelLabels)}
          value={parent.education}
          onChange={(v) => onChange(prefix, 'education', v)}
          error={errors[`${prefix}.education`]}
        />
      </View>
    </Card>
  )
}

const styles = StyleSheet.create({
  intro: { fontSize: fontSizes.md, color: colors.textMuted },
  progressHeader: { gap: spacing.sm },
  steps: { gap: spacing.sm, paddingVertical: spacing.xs },
  step: {
    minWidth: 132,
    padding: spacing.sm,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.md,
    backgroundColor: colors.surface,
    gap: 2,
  },
  stepCurrent: { borderColor: colors.primary, backgroundColor: colors.primarySoft },
  stepTitle: { fontSize: fontSizes.sm, color: colors.text },
  stepState: { fontSize: fontSizes.xs, color: colors.textMuted },
  stepDone: { color: colors.success },
  stepMissing: { color: colors.warning },
  actions: { flexDirection: 'row', justifyContent: 'space-between', gap: spacing.md },
  stack: { gap: spacing.md },
  note: { fontSize: fontSizes.sm, color: colors.textMuted },
  error: { color: colors.warning, fontSize: fontSizes.sm },
})
