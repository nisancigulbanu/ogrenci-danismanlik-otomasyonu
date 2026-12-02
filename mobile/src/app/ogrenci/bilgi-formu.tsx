import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { ApiError } from '../../api/client'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse, ProvinceItem } from '../../api/types'
import { choices, ChoiceField, InfoFormPdfButton, ProvinceField, YesNoField } from '../../components/infoForm'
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
  parentsRelationshipLabels,
  studentEmploymentLabels,
  toDraft,
  toRequest,
  validateDraft,
  type InfoFormDraft,
  type ParentDraft,
} from '../../lib/infoForm'
import { colors, fontSizes, spacing } from '../../theme'

/**
 * Öğrenci bilgi formu (web'deki StudentInfoFormPage). İki bölüm (6.1): fakültenin basılı formu (TF-ÖİŞL-13) satırları
 * aynı sırada, ardından burs değerlendirme bilgileri. Formu yalnızca öğrenci doldurur; danışmanı ve bölüm başkanı
 * salt okunur görür. Doğrulama sunucudadır; buradaki ön kontrol yalnızca hızlı geri bildirim içindir.
 */
export default function InfoFormScreen() {
  const query = useQuery({ queryKey: ['info-form', 'mine'], queryFn: infoFormsApi.getMine })
  const provinces = useQuery({ queryKey: ['provinces'], queryFn: infoFormsApi.provinces, staleTime: Infinity })
  // Kayıttan sonra form yeniden kurulur; "kaydedildi" mesajı kaybolmasın diye durum burada tutulur
  const [savedMessage, setSavedMessage] = useState(false)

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
      savedMessage={savedMessage}
      setSavedMessage={setSavedMessage}
    />
  )
}

function Editor({
  saved,
  provinces,
  savedMessage,
  setSavedMessage,
}: {
  saved: InfoFormResponse
  provinces: ProvinceItem[]
  savedMessage: boolean
  setSavedMessage: (value: boolean) => void
}) {
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<InfoFormDraft>(() => toDraft(saved.fields))
  const [errors, setErrors] = useState<Record<string, string>>({})

  const save = useMutation({
    mutationFn: () => infoFormsApi.saveMine(toRequest(draft)),
    onSuccess: (data) => {
      queryClient.setQueryData(['info-form', 'mine'], data)
      setSavedMessage(true)
    },
    onError: (error) => {
      if (error instanceof ApiError && error.fieldErrors) setErrors(error.fieldErrors)
    },
  })

  const set = (key: keyof InfoFormDraft, value: string) => {
    setDraft((current) => ({ ...current, [key]: value }))
    setSavedMessage(false)
  }
  const setParent = (parent: 'mother' | 'father', key: keyof ParentDraft, value: string) => {
    setDraft((current) => ({ ...current, [parent]: { ...current[parent], [key]: value } }))
    setSavedMessage(false)
  }
  const submit = () => {
    const found = validateDraft(draft, saved.scholarships.length)
    setErrors(found)
    if (Object.keys(found).length === 0) save.mutate()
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
  const errorCount = Object.keys(errors).length
  const errorSummary =
    errorCount > 0 ? <Alert>{`Formda düzeltilmesi gereken ${errorCount} alan var. Hatalar ilgili alanların altında gösteriliyor.`}</Alert> : null

  return (
    <Screen inTabs>
      <AppText style={styles.intro}>
        {saved.submittedAt
          ? `İlk gönderim ${formatLocalDate(saved.submittedAt)}${saved.updatedAt ? ` · son güncelleme ${formatLocalDate(saved.updatedAt)}` : ''}`
          : 'Danışmanınızın sizi tanıması ve burs değerlendirmesi için formu doldurun. * işaretli alanlar zorunludur.'}
      </AppText>
      {savedMessage ? <Alert variant="info">Formunuz kaydedildi. Danışmanınız ve bölüm başkanınız güncel bilgileri görebilir.</Alert> : null}
      {errorSummary}

      <StudentPhotoSection uploadedAt={saved.photoUploadedAt} />

      <Card title="Öğrenci bilgi formu">
        <View style={styles.stack}>
          <AppText style={styles.note}>
            Fakültenin "Öğrenci Bilgi Formu" (TF-ÖİŞL-13) ile aynıdır. Adınız, numaranız, bölümünüz, öğretim türünüz ve GANO'nuz
            OBİS'ten alınır.
          </AppText>
          {saved.fields ? <InfoFormPdfButton /> : null}
          <TextField
            label="T.C. kimlik no"
            value={draft.nationalId}
            onChangeText={(v) => set('nationalId', v)}
            error={errors.nationalId}
            keyboardType="number-pad"
            maxLength={11}
          />
          {choice('bloodType', 'Kan grubu', bloodTypeLabels)}
          {text('mobilePhone', 'Cep tel no', 'phone-pad')}
          {text('personalEmail', 'E-posta', 'email-address')}
          <ProvinceField
            label="Doğum yeri (il)"
            provinces={provinces}
            value={draft.birthProvinceCode}
            onChange={(v) => set('birthProvinceCode', v)}
            error={errors.birthProvinceCode}
          />
          <DateField label="Doğum tarihi" value={draft.birthDate} onChange={(v) => set('birthDate', v)} quick={[]} error={errors.birthDate} />
          {text('nationality', 'Uyruğu')}
          <SubTitle>Adres</SubTitle>
          {choice('housing', 'Kaldığınız yer *', housingLabels)}
          {draft.housing === 'Other' ? text('housingOtherDescription', 'Diğer: kaldığınız yer *') : null}
          {area('familyAddress', 'Ailenizin halen oturmakta olduğu ev adresi', 500)}
          <ProvinceField
            label="Ailenizin yaşadığı il"
            provinces={provinces}
            value={draft.familyProvinceCode}
            onChange={(v) => set('familyProvinceCode', v)}
            error={errors.familyProvinceCode}
          />
          {text('familyPhone', 'Ailenizin telefon numarası', 'phone-pad')}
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

      <ParentCard title="Anne" prefix="mother" parent={draft.mother} errors={errors} onChange={setParent} />
      <ParentCard title="Baba" prefix="father" parent={draft.father} errors={errors} onChange={setParent} />

      <Card title="Aile">
        <View style={styles.stack}>
          {draft.mother.isAlive === 'true' && draft.father.isAlive === 'true'
            ? choice('parentsRelationship', 'Anne-baba birlikte mi yaşıyor? *', parentsRelationshipLabels)
            : null}
          {yesNo('hasDisabledFamilyMember', 'Ailede engelli birey var mı? *')}
          {draft.hasDisabledFamilyMember === 'true' ? (
            <>
              {check('disabledFamilyMemberIsMother', 'Anne')}
              {check('disabledFamilyMemberIsFather', 'Baba')}
              {check('disabledFamilyMemberIsSibling', 'Kardeş')}
              {draft.disabledFamilyMemberIsSibling === 'true' ? text('disabledSiblingDescription', 'Kardeş: açıklama') : null}
            </>
          ) : null}
          {text('householdMonthlyIncome', 'Ailenizin ortalama aylık geliri (TL) *', 'decimal-pad')}
          {choice('familyHome', 'Ailenizin oturduğu ev *', familyHomeLabels)}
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

      <Card title="Burs değerlendirme bilgileri">
        <View style={styles.stack}>
          <AppText style={styles.note}>
            Burs puanınız bu bilgilerle hesaplanır. Burs, kredi ve çalışma bilgileri fakülte formunun son satırlarına da yazılır.
          </AppText>
          {yesNo('receivesScholarship', 'Burs veya öğrenim kredisi alıyor musunuz? *')}
          {draft.receivesScholarship === 'true' || saved.scholarships.length > 0 ? <ScholarshipsEditor items={saved.scholarships} /> : null}
          {choice('employment', 'Çalışıyor musunuz? *', studentEmploymentLabels)}
          {draft.employment && draft.employment !== 'None' ? text('studentMonthlyIncome', 'Aylık geliriniz (TL)', 'decimal-pad') : null}
          {text('householdSize', 'Hanede yaşayan kişi sayısı (siz dahil) *', 'number-pad')}
          {text('realEstateCount', 'Oturulan ev dışındaki gayrimenkul sayısı', 'number-pad')}
          {text('vehicleCount', 'Ailenin araç sayısı', 'number-pad')}
          {yesNo('hasUnreportedHealthIssue', 'Raporu olmayan bir sağlık sorununuz var mı? *')}
          {draft.hasUnreportedHealthIssue === 'true' ? area('unreportedHealthIssueDescription', 'Açıklama', 500) : null}
          {yesNo('isNationalAthlete', 'Milli sporcu musunuz? *')}
          {yesNo('isDisasterVictim', 'Son bir yıl içinde afetzede oldunuz mu? *')}
        </View>
      </Card>

      <Checkbox
        label="Yukarıda yer alan bilgilerin tarafımdan doğru ve eksiksiz olarak doldurulduğunu beyan ederim. *"
        checked={draft.declarationAccepted}
        onChange={(checked) => {
          setDraft((current) => ({ ...current, declarationAccepted: checked }))
          setSavedMessage(false)
        }}
      />
      {errors.declarationAccepted ? <AppText style={styles.error}>{errors.declarationAccepted}</AppText> : null}
      {/* Uzun formda düğmenin yanında da özet: kullanıcı en üste kaydırmadan neden gönderilmediğini görür */}
      {errorSummary}
      {save.isError && !(save.error instanceof ApiError && save.error.fieldErrors) ? <Alert>{errorText(save.error, 'Form kaydedilemedi.')}</Alert> : null}
      {savedMessage ? <Alert variant="info">Formunuz kaydedildi.</Alert> : null}
      <Button title={saved.fields ? 'Değişiklikleri kaydet' : 'Formu gönder'} onPress={submit} loading={save.isPending} />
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
  stack: { gap: spacing.md },
  note: { fontSize: fontSizes.sm, color: colors.textMuted },
  error: { color: colors.warning, fontSize: fontSizes.sm },
})
