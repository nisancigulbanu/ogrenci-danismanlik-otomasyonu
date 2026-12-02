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
  familyHomeLabels,
  housingLabels,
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
import { InfoFormPdfButton } from './InfoFormPdfButton'
import { StudentPhotoCard } from './PhotoCard'
import { ScholarshipsEditor } from './ScholarshipsEditor'

/**
 * Öğrenci bilgi formu. İki bölüm (6.1):
 * 1. Fakültenin basılı "Öğrenci Bilgi Formu" (TF-ÖİŞL-13): satırlar formdakiyle aynı sırada ve ifadede; PDF çıktısı bu düzende.
 *    Ad, öğrenci no, bölüm, öğretim türü ve GANO OBİS'ten gelir, burada sorulmaz.
 * 2. Burs değerlendirme bilgileri: burs puanı için gereken, fakülte formunda olmayan alanlar ve burs satırları.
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
  // Formdaki işaret kutuları (ailede engelli birey, ailenin sahip oldukları): işaretli = 'true', boş = ''
  const check = (key: keyof InfoFormDraft, label: string) => (
    <Checkbox label={label} checked={draft[key] === 'true'} onChange={(e) => set(key, e.target.checked ? 'true' : '')} />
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

        <Card
          title="Öğrenci bilgi formu"
          actions={
            saved.fields ? <InfoFormPdfButton load={infoFormsApi.pdfMine} fileName="ogrenci-bilgi-formu.pdf" /> : null
          }
        >
          <p className={styles.note}>
            Fakültenin "Öğrenci Bilgi Formu" (TF-ÖİŞL-13) ile aynıdır; danışmanınız formu bu düzende PDF olarak alabilir. Adınız,
            öğrenci numaranız, bölümünüz, öğretim türünüz ve GANO'nuz OBİS'ten otomatik alınır.
          </p>
          <div className={styles.grid}>
            {text('nationalId', 'T.C. kimlik no', { inputMode: 'numeric', maxLength: 11, autoComplete: 'off' })}
            {select('bloodType', 'Kan grubu', optionsOf(bloodTypeLabels))}
            {text('mobilePhone', 'Cep tel no', { type: 'tel', placeholder: '0532 123 45 67', autoComplete: 'tel' })}
            {text('personalEmail', 'E-posta', { type: 'email', autoComplete: 'email' })}
            {select('birthProvinceCode', 'Doğum yeri (il)', provinceOptions)}
            {text('birthDate', 'Doğum tarihi', { type: 'date' })}
            {text('nationality', 'Uyruğu', { placeholder: 'ör. T.C.' })}
          </div>

          <h3 className={styles.subheading}>Adres</h3>
          <div className={styles.grid}>
            {select('housing', 'Kaldığınız yer *', optionsOf(housingLabels))}
            {draft.housing === 'Other' ? text('housingOtherDescription', 'Diğer: kaldığınız yer *') : null}
          </div>
          <div className={styles.stack}>
            {area('familyAddress', 'Ailenizin halen oturmakta olduğu ev adresi', 500)}
            <div className={styles.grid}>
              {select('familyProvinceCode', 'Ailenizin yaşadığı il', provinceOptions)}
              {text('familyPhone', 'Ailenizin telefon numarası', { type: 'tel' })}
              {text('highSchool', 'Önceki mezun olduğunuz okul')}
            </div>
          </div>

          <h3 className={styles.subheading}>Sağlık ve özel durumlar</h3>
          <p className={styles.note}>
            Bu bölüm özel nitelikli kişisel veri içerir; yalnızca danışmanınız ve bölüm başkanınız görür.
          </p>
          <div className={styles.stack}>
            {yesNo('hasReportedDisability', 'Engel durumu: raporlu bir engeliniz var mı? *')}
            {draft.hasReportedDisability === 'true' ? (
              <div className={styles.grid}>
                {text('disabilityPercentage', 'Engel oranı (%) *', { inputMode: 'numeric' })}
                {text('disabilityDescription', 'Engel türü', { placeholder: 'ör. görme' })}
              </div>
            ) : null}
            {yesNo('hasChronicCondition', 'Kronik hastalığınız var mı? *')}
            {draft.hasChronicCondition === 'true' ? area('chronicConditionDescription', 'Kronik hastalık', 500) : null}
            {yesNo('isMartyrOrVeteranRelative', 'Şehit veya gazi çocuğu musunuz? *')}
            {yesNo('grewUpInStateCare', 'Yetiştirme yurdunda kaldınız mı? *')}
          </div>
        </Card>

        <div className={styles.parents}>
          <ParentCard title="Anne" prefix="mother" parent={draft.mother} errors={errors} onChange={setParent} />
          <ParentCard title="Baba" prefix="father" parent={draft.father} errors={errors} onChange={setParent} />
        </div>

        <Card title="Aile">
          <div className={styles.grid}>
            {draft.mother.isAlive === 'true' && draft.father.isAlive === 'true'
              ? select('parentsRelationship', 'Anne-baba birlikte mi yaşıyor? *', optionsOf(parentsRelationshipLabels))
              : null}
            {text('householdMonthlyIncome', 'Ailenizin ortalama aylık geliri (TL) *', {
              inputMode: 'decimal',
              placeholder: 'ör. 25.000',
              hint: 'Maaş/ücret, kira, yan gelir vb. toplamı',
            })}
            {select('familyHome', 'Ailenizin oturduğu ev *', optionsOf(familyHomeLabels))}
          </div>
          <div className={styles.stack}>
            {yesNo('hasDisabledFamilyMember', 'Ailede engelli birey var mı? *')}
            {draft.hasDisabledFamilyMember === 'true' ? (
              <fieldset className={styles.checks}>
                <legend>Kim?</legend>
                {check('disabledFamilyMemberIsMother', 'Anne')}
                {check('disabledFamilyMemberIsFather', 'Baba')}
                {check('disabledFamilyMemberIsSibling', 'Kardeş')}
              </fieldset>
            ) : null}
            {draft.hasDisabledFamilyMember === 'true' && draft.disabledFamilyMemberIsSibling === 'true'
              ? text('disabledSiblingDescription', 'Kardeş: açıklama', { placeholder: 'ör. %60 zihinsel' })
              : null}
            <fieldset className={styles.checks}>
              <legend>Ailenizin sahip olduğu (hisseli ya da bütün)</legend>
              {check('ownsSummerHouse', 'Yazlık ev')}
              {check('ownsShop', 'Dükkân')}
              {check('ownsRentalHouse', 'Kira getiren ev')}
              {check('ownsCar', 'Araba')}
            </fieldset>
          </div>
          <h3 className={styles.subheading}>Kardeş sayısı</h3>
          <div className={styles.grid}>
            {text('siblingsInPrimarySchool', 'Okul öncesi, ilköğretim ve ortaokulda okuyan *', { inputMode: 'numeric' })}
            {text('siblingsInHighSchool', 'Lise ve açık öğretimde okuyan *', { inputMode: 'numeric' })}
            {text('siblingsInUniversityInCity', 'Üniversitede (kent içi) okuyan *', { inputMode: 'numeric' })}
            {text('siblingsInUniversityOutOfCity', 'Üniversitede (kent dışı) okuyan *', { inputMode: 'numeric' })}
            {text('siblingCount', 'Toplam kardeş sayısı *', { inputMode: 'numeric' })}
          </div>
        </Card>

        <Card title="Burs değerlendirme bilgileri">
          <p className={styles.note}>
            Burs puanınız bu bilgilerle hesaplanır. Burs, kredi ve çalışma bilgileri fakülte formunun son satırlarına da yazılır;
            diğerleri PDF'e girmez.
          </p>
          <div className={styles.stack}>
            {yesNo('receivesScholarship', 'Burs veya öğrenim kredisi alıyor musunuz? *')}
          </div>
          {draft.receivesScholarship === 'true' || saved.scholarships.length > 0 ? <ScholarshipsEditor items={saved.scholarships} /> : null}
          <div className={`${styles.grid} ${styles.spaced}`}>
            {select('employment', 'Çalışıyor musunuz? *', optionsOf(studentEmploymentLabels))}
            {draft.employment && draft.employment !== 'None'
              ? text('studentMonthlyIncome', 'Aylık geliriniz (TL)', { inputMode: 'decimal' })
              : null}
            {text('householdSize', 'Hanede yaşayan kişi sayısı (siz dahil) *', { inputMode: 'numeric' })}
            {text('realEstateCount', 'Oturulan ev dışındaki gayrimenkul sayısı', { inputMode: 'numeric', placeholder: '0' })}
            {text('vehicleCount', 'Ailenin araç sayısı', { inputMode: 'numeric', placeholder: '0' })}
          </div>
          <div className={styles.stack}>
            {yesNo('hasUnreportedHealthIssue', 'Raporu olmayan bir sağlık sorununuz var mı? *')}
            {draft.hasUnreportedHealthIssue === 'true' ? area('unreportedHealthIssueDescription', 'Açıklama', 500) : null}
            {yesNo('isNationalAthlete', 'Milli sporcu musunuz? *')}
            {yesNo('isDisasterVictim', 'Son bir yıl içinde afetzede oldunuz mu? *')}
          </div>
        </Card>

        <div className={styles.footer}>
          <Checkbox
            label="Yukarıda yer alan bilgilerin tarafımdan doğru ve eksiksiz olarak doldurulduğunu beyan ederim. *"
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
        {parent.isAlive === 'true' ? (
          <>
            {field('phone', 'Cep tel no', { type: 'tel' })}
            {field('occupation', 'Mesleği')}
            <YesNoField
              label="Sosyal güvencesi var mı?"
              name={`${prefix}-hasSocialSecurity`}
              value={parent.hasSocialSecurity}
              onChange={(v) => onChange(prefix, 'hasSocialSecurity', v)}
              error={errors[`${prefix}.hasSocialSecurity`]}
            />
            {field('workplace', 'İş yerinin adı')}
            {field('monthlyIncome', 'Aylık geliri (TL)', { inputMode: 'decimal' })}
          </>
        ) : null}
        {select('education', 'Öğrenim durumu', optionsOf(educationLevelLabels))}
      </div>
    </Card>
  )
}
