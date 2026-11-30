import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse, ProvinceItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { PageHeader } from '../../components/PageHeader'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { YesNoField } from '../../components/YesNoField'
import { formatDateTimeWithYear } from '../../lib/format'
import {
  bloodTypeLabels,
  educationLevelLabels,
  employmentStatusLabels,
  familyHomeLabels,
  genderLabels,
  housingLabels,
  maritalStatusLabels,
  optionsOf,
  parentsRelationshipLabels,
  studentEmploymentLabels,
  toDraft,
  toRequest,
  validateDraft,
  type InfoFormDraft,
  type ParentDraft,
} from '../../lib/infoForm'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './InfoForm.module.css'
import { StudentPhotoCard } from './PhotoCard'
import { ScholarshipsEditor } from './ScholarshipsEditor'

/**
 * Öğrenci bilgi formu (5.4): kişisel bilgiler, sağlık ve özel durumlar, anne-baba, aile ve ekonomik durum, öğrencinin geliri.
 * Formu yalnızca öğrenci doldurur; danışmanı ve bölüm başkanı salt okunur görür. KVKK onayı hesap kapısında alınır.
 * Burs satırları (5.5) formdan bağımsız, hemen kaydedilir (ScholarshipsEditor). Fotoğraf (5.6) da ayrı, seçildiği anda yüklenir (StudentPhotoCard).
 */
export function StudentInfoFormPage() {
  const query = useQuery({ queryKey: ['info-form', 'mine'], queryFn: infoFormsApi.getMine })
  const provinces = useQuery({ queryKey: ['provinces'], queryFn: infoFormsApi.provinces, staleTime: Infinity })
  // Kayıttan sonra düzenleyici yeniden kurulur; "kaydedildi" mesajı kaybolmasın diye durum burada tutulur
  const [savedMessage, setSavedMessage] = useState(false)

  if (query.isError || provinces.isError) {
    return (
      <>
        <PageHeader title="Bilgi formum" />
        <Alert>{errorText(query.error ?? provinces.error, 'Bilgi formu yüklenemedi.')}</Alert>
      </>
    )
  }
  if (query.isPending || provinces.isPending) {
    return <Spinner label="Bilgi formu yükleniyor" />
  }
  // Kayıttan sonra yeni değerlerle baştan kurulsun diye anahtar kayıt zamanına bağlı
  return (
    <InfoFormEditor
      key={query.data.updatedAt ?? query.data.submittedAt ?? 'new'}
      saved={query.data}
      provinces={provinces.data}
      savedMessage={savedMessage}
      setSavedMessage={setSavedMessage}
    />
  )
}

function InfoFormEditor({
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
      window.scrollTo?.({ top: 0 })
    },
    onError: (error) => {
      if (error instanceof ApiError && error.fieldErrors) {
        setErrors(error.fieldErrors)
      }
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

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const found = validateDraft(draft, saved.scholarships.length)
    setErrors(found)
    if (Object.keys(found).length > 0) {
      window.scrollTo?.({ top: 0 })
      return
    }
    save.mutate()
  }

  const provinceOptions = [{ value: '', label: 'Seçiniz' }, ...provinces.map((p) => ({ value: String(p.code), label: p.name }))]
  const errorCount = Object.keys(errors).length

  // Kısa bağlayıcılar: alanın değeri, değişikliği ve hatası tek yerden
  const text = (key: keyof InfoFormDraft, label: string, extra: Partial<Parameters<typeof TextField>[0]> = {}) => (
    <TextField label={label} value={draft[key] as string} onChange={(e) => set(key, e.target.value)} error={errors[key]} {...extra} />
  )
  const select = (key: keyof InfoFormDraft, label: string, options: { value: string; label: string }[]) => (
    <Select label={label} options={options} value={draft[key] as string} onChange={(e) => set(key, e.target.value)} error={errors[key]} />
  )
  const yesNo = (key: keyof InfoFormDraft, label: string) => (
    <YesNoField label={label} value={draft[key] as string} onChange={(v) => set(key, v)} error={errors[key]} />
  )
  const area = (key: keyof InfoFormDraft, label: string, maxLength: number) => (
    <TextArea label={label} value={draft[key] as string} maxLength={maxLength} onChange={(e) => set(key, e.target.value)} error={errors[key]} />
  )

  return (
    <>
      <PageHeader
        title="Bilgi formum"
        description={
          saved.submittedAt
            ? `İlk gönderim ${formatDateTimeWithYear(saved.submittedAt)}${saved.updatedAt ? ` · son güncelleme ${formatDateTimeWithYear(saved.updatedAt)}` : ''}`
            : 'Danışmanınızın sizi tanıması ve burs değerlendirmesi için formu doldurun. * işaretli alanlar zorunludur.'
        }
      />

      <div className={styles.messages} aria-live="polite">
        {savedMessage ? <Alert variant="info">Formunuz kaydedildi. Danışmanınız ve bölüm başkanınız güncel bilgileri görebilir.</Alert> : null}
        {errorCount > 0 ? <Alert>Formda düzeltilmesi gereken {errorCount} alan var. Hatalar ilgili alanların altında gösteriliyor.</Alert> : null}
        {save.isError && !(save.error instanceof ApiError && save.error.fieldErrors) ? (
          <Alert>{errorText(save.error, 'Form kaydedilemedi.')}</Alert>
        ) : null}
      </div>

      <form className={styles.form} onSubmit={submit} noValidate>
        <StudentPhotoCard uploadedAt={saved.photoUploadedAt} />

        <Card title="Kişisel bilgiler">
          <div className={styles.grid}>
            {text('birthDate', 'Doğum tarihi', { type: 'date' })}
            {select('birthProvinceCode', 'Doğum yeri (il)', provinceOptions)}
            {select('gender', 'Cinsiyet', optionsOf(genderLabels))}
            {select('maritalStatus', 'Medeni hâl', optionsOf(maritalStatusLabels))}
            {select('bloodType', 'Kan grubu', optionsOf(bloodTypeLabels))}
            {text('mobilePhone', 'Cep telefonu', { type: 'tel', placeholder: '0532 123 45 67', autoComplete: 'tel' })}
            {text('personalEmail', 'Kişisel e-posta', { type: 'email', autoComplete: 'email' })}
            {select('housing', 'Kaldığınız yer *', optionsOf(housingLabels))}
          </div>
          <div className={styles.stack}>
            {area('currentAddress', 'Şu anki adresiniz', 500)}
            <div className={styles.grid}>
              {text('highSchool', 'Mezun olduğunuz lise')}
              {text('foreignLanguages', 'Yabancı dil ve seviyesi', { placeholder: 'ör. İngilizce B1' })}
            </div>
            {area('hobbies', 'Hobileriniz ve becerileriniz', 500)}
          </div>
        </Card>

        <Card title="Sağlık ve özel durumlar">
          <p className={styles.note}>
            Bu bölüm özel nitelikli kişisel veri içerir; yalnızca danışmanınız ve bölüm başkanınız görür. Bilgiler burs
            değerlendirmesinde ve size destek olmak için kullanılır.
          </p>
          <div className={styles.stack}>
            {yesNo('hasReportedDisability', 'Resmi (raporlu) bir engeliniz var mı? *')}
            {draft.hasReportedDisability === 'true' ? (
              <div className={styles.grid}>
                {text('disabilityPercentage', 'Engel oranı (%) *', { inputMode: 'numeric' })}
                {text('disabilityDescription', 'Açıklama')}
              </div>
            ) : null}
            {yesNo('hasUnreportedHealthIssue', 'Raporu olmayan bir sağlık sorununuz var mı? *')}
            {draft.hasUnreportedHealthIssue === 'true' ? area('unreportedHealthIssueDescription', 'Açıklama', 500) : null}
            {yesNo('hasChronicCondition', 'Kronik bir hastalığınız ya da sürekli kullandığınız bir ilaç var mı? *')}
            {draft.hasChronicCondition === 'true' ? area('chronicConditionDescription', 'Açıklama', 500) : null}
          </div>
          <h3 className={styles.subheading}>Öncelikli gruplar</h3>
          <div className={styles.grid}>
            {yesNo('isMartyrOrVeteranRelative', 'Şehit veya gazi yakını mısınız? *')}
            {yesNo('grewUpInStateCare', 'Devlet korumasında / yetiştirme yurdunda mı büyüdünüz? *')}
            {yesNo('isNationalAthlete', 'Milli sporcu musunuz? *')}
            {yesNo('isDisasterVictim', 'Son bir yıl içinde afetzede oldunuz mu? *')}
          </div>
        </Card>

        <div className={styles.parents}>
          <ParentCard title="Anne bilgileri" prefix="mother" parent={draft.mother} errors={errors} onChange={setParent} />
          <ParentCard title="Baba bilgileri" prefix="father" parent={draft.father} errors={errors} onChange={setParent} />
        </div>

        <Card title="Aile ve ekonomik durum">
          <div className={styles.grid}>
            {draft.mother.isAlive === 'true' && draft.father.isAlive === 'true'
              ? select('parentsRelationship', 'Anne-babanızın durumu *', optionsOf(parentsRelationshipLabels))
              : null}
            {select('familyProvinceCode', 'Ailenizin yaşadığı il', provinceOptions)}
            {text('householdSize', 'Hanede yaşayan kişi sayısı (siz dahil) *', { inputMode: 'numeric' })}
            {text('householdMonthlyIncome', 'Hanenin aylık toplam net geliri (TL) *', { inputMode: 'decimal', placeholder: 'ör. 25.000' })}
            {select('familyHome', 'Ailenizin oturduğu ev *', optionsOf(familyHomeLabels))}
            {text('realEstateCount', 'Oturulan ev dışındaki gayrimenkul sayısı', { inputMode: 'numeric', placeholder: '0' })}
            {text('vehicleCount', 'Ailenin araç sayısı', { inputMode: 'numeric', placeholder: '0' })}
          </div>
          <div className={styles.stack}>
            {area('familyAddress', 'Ailenizin adresi', 500)}
            {yesNo('hasDisabledOrDependentFamilyMember', 'Ailenizde %40 ve üzeri engelli ya da bakıma muhtaç hasta biri var mı? *')}
            {draft.hasDisabledOrDependentFamilyMember === 'true' ? area('disabledOrDependentFamilyMemberDescription', 'Açıklama', 500) : null}
          </div>
          <h3 className={styles.subheading}>Kardeşler</h3>
          <div className={styles.grid}>
            {text('siblingCount', 'Kardeş sayısı *', { inputMode: 'numeric' })}
            {text('siblingsInUniversity', 'Üniversitede okuyan *', { inputMode: 'numeric' })}
            {text('siblingsInHighSchool', 'Lisede okuyan *', { inputMode: 'numeric' })}
            {text('siblingsInPrimarySchool', 'İlkokul veya ortaokulda okuyan *', { inputMode: 'numeric' })}
          </div>
        </Card>

        <Card title="Geliriniz">
          <div className={styles.grid}>
            {select('employment', 'Çalışma durumunuz *', optionsOf(studentEmploymentLabels))}
            {draft.employment && draft.employment !== 'None'
              ? text('studentMonthlyIncome', 'Aylık geliriniz (TL)', { inputMode: 'decimal' })
              : null}
          </div>
          <div className={styles.stack}>
            {yesNo('receivesScholarship', 'Burs veya kredi alıyor musunuz? *')}
          </div>
          {draft.receivesScholarship === 'true' || saved.scholarships.length > 0 ? <ScholarshipsEditor items={saved.scholarships} /> : null}
        </Card>

        <Card title="Diğer">
          {area('otherNotes', 'Belirtmek istediğiniz diğer hususlar', 1000)}
        </Card>

        <div className={styles.footer}>
          <Checkbox
            label="Yukarıdaki bilgilerin doğru olduğunu ve değişiklikleri güncel tutacağımı beyan ederim. *"
            checked={draft.declarationAccepted}
            onChange={(e) => {
              setDraft((current) => ({ ...current, declarationAccepted: e.target.checked }))
              setSavedMessage(false)
            }}
          />
          {errors.declarationAccepted ? <p className={styles.error}>{errors.declarationAccepted}</p> : null}
          <div>
            <Button type="submit" loading={save.isPending}>
              {saved.fields ? 'Değişiklikleri kaydet' : 'Formu gönder'}
            </Button>
          </div>
        </div>
      </form>
    </>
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
  const field = (key: keyof ParentDraft, label: string, extra: Partial<Parameters<typeof TextField>[0]> = {}) => (
    <TextField label={label} value={parent[key]} onChange={(e) => onChange(prefix, key, e.target.value)} error={errors[`${prefix}.${key}`]} {...extra} />
  )
  const select = (key: keyof ParentDraft, label: string, options: { value: string; label: string }[]) => (
    <Select label={label} options={options} value={parent[key]} onChange={(e) => onChange(prefix, key, e.target.value)} error={errors[`${prefix}.${key}`]} />
  )
  return (
    <Card title={title}>
      <div className={styles.stack}>
        {field('fullName', 'Adı soyadı')}
        <YesNoField
          label="Hayatta mı? *"
          name={`${prefix}-isAlive`}
          value={parent.isAlive}
          onChange={(v) => onChange(prefix, 'isAlive', v)}
          error={errors[`${prefix}.isAlive`]}
        />
        {parent.isAlive === 'false' ? field('deathYear', 'Vefat yılı', { inputMode: 'numeric' }) : null}
        {select('education', 'Öğrenim durumu', optionsOf(educationLevelLabels))}
        {parent.isAlive === 'true' ? (
          <>
            {field('phone', 'Telefonu', { type: 'tel' })}
            {select('employment', 'Çalışma durumu', optionsOf(employmentStatusLabels))}
            {field('occupation', 'Mesleği')}
            {field('monthlyIncome', 'Aylık geliri (TL)', { inputMode: 'decimal' })}
          </>
        ) : null}
      </div>
    </Card>
  )
}
