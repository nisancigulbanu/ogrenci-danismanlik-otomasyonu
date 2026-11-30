import type {
  BloodType,
  EducationLevel,
  EmploymentStatus,
  FamilyHome,
  Gender,
  InfoFormFields,
  InfoFormRequest,
  MaritalStatus,
  ParentInfo,
  ParentsRelationship,
  ScholarshipItem,
  ScholarshipType,
  StudentEmployment,
  StudentHousing,
} from '../api/types'

// Öğrenci bilgi formu (5.4; web/src/lib/infoForm.ts ile aynı): seçenek etiketleri, form taslağı ↔ API dönüşümü ve istemci tarafı ön kontrol.
// Asıl doğrulama sunucudadır; buradaki kontrol yalnızca kullanıcıya hızlı geri bildirim içindir.

export const genderLabels: Record<Gender, string> = { Female: 'Kadın', Male: 'Erkek' }
export const maritalStatusLabels: Record<MaritalStatus, string> = { Single: 'Bekâr', Married: 'Evli' }
export const bloodTypeLabels: Record<BloodType, string> = {
  APositive: 'A Rh+',
  ANegative: 'A Rh-',
  BPositive: 'B Rh+',
  BNegative: 'B Rh-',
  AbPositive: 'AB Rh+',
  AbNegative: 'AB Rh-',
  ZeroPositive: '0 Rh+',
  ZeroNegative: '0 Rh-',
}
export const housingLabels: Record<StudentHousing, string> = {
  WithFamily: 'Ailemin yanında',
  KykDormitory: 'KYK yurdu',
  PrivateDormitory: 'Özel yurt',
  StudentHouse: 'Öğrenci evi',
  Other: 'Diğer',
}
export const parentsRelationshipLabels: Record<ParentsRelationship, string> = {
  Together: 'Birlikte',
  Divorced: 'Boşanmış',
  Separated: 'Ayrı yaşıyor',
}
export const familyHomeLabels: Record<FamilyHome, string> = {
  Owned: 'Kendi evi',
  Rented: 'Kira',
  RentFree: 'Lojman / kira ödemeden',
  Mortgaged: 'Kredi ile alınmış ev',
}
export const educationLevelLabels: Record<EducationLevel, string> = {
  None: 'Okur-yazar değil / okul bitirmedi',
  Primary: 'İlkokul',
  Middle: 'Ortaokul',
  HighSchool: 'Lise',
  Associate: 'Ön lisans',
  Bachelor: 'Lisans',
  Postgraduate: 'Yüksek lisans / doktora',
}
export const employmentStatusLabels: Record<EmploymentStatus, string> = {
  Working: 'Çalışıyor',
  NotWorking: 'Çalışmıyor',
  Retired: 'Emekli',
}
export const studentEmploymentLabels: Record<StudentEmployment, string> = {
  None: 'Çalışmıyorum',
  PartTime: 'Yarı zamanlı (part-time) çalışıyorum',
  FullTimeInsured: 'Sigortalı tam zamanlı çalışıyorum',
}

/** Seçenek listesi (açılır listeler için); ilk seçenek boş "Seçiniz". */
export function optionsOf<T extends string>(labels: Record<T, string>, emptyLabel = 'Seçiniz'): { value: string; label: string }[] {
  return [{ value: '', label: emptyLabel }, ...(Object.entries(labels) as [T, string][]).map(([value, label]) => ({ value, label }))]
}

/** Formdaki her alan metin olarak tutulur (boş = ''); evet/hayır soruları 'true' / 'false' / ''. */
export type ParentDraft = { [K in keyof ParentInfo]-?: string }
export type InfoFormDraft = {
  [K in keyof InfoFormFields]-?: K extends 'mother' | 'father' ? ParentDraft : string
} & { declarationAccepted: boolean }

type ScalarKey = Exclude<keyof InfoFormFields, 'mother' | 'father'>

const integerKeys = new Set<string>([
  'birthProvinceCode',
  'disabilityPercentage',
  'familyProvinceCode',
  'householdSize',
  'realEstateCount',
  'vehicleCount',
  'siblingCount',
  'siblingsInUniversity',
  'siblingsInHighSchool',
  'siblingsInPrimarySchool',
  'deathYear',
])
const amountKeys = new Set<string>(['householdMonthlyIncome', 'studentMonthlyIncome', 'monthlyIncome'])
const booleanKeys = new Set<string>([
  'hasReportedDisability',
  'hasUnreportedHealthIssue',
  'hasChronicCondition',
  'isMartyrOrVeteranRelative',
  'grewUpInStateCare',
  'isNationalAthlete',
  'isDisasterVictim',
  'hasDisabledOrDependentFamilyMember',
  'isAlive',
  'receivesScholarship',
])

const parentKeys: (keyof ParentInfo)[] = ['fullName', 'isAlive', 'deathYear', 'phone', 'education', 'employment', 'occupation', 'monthlyIncome']
const scalarKeys: ScalarKey[] = [
  'birthDate',
  'birthProvinceCode',
  'gender',
  'maritalStatus',
  'bloodType',
  'mobilePhone',
  'personalEmail',
  'housing',
  'currentAddress',
  'highSchool',
  'foreignLanguages',
  'hobbies',
  'hasReportedDisability',
  'disabilityPercentage',
  'disabilityDescription',
  'hasUnreportedHealthIssue',
  'unreportedHealthIssueDescription',
  'hasChronicCondition',
  'chronicConditionDescription',
  'isMartyrOrVeteranRelative',
  'grewUpInStateCare',
  'isNationalAthlete',
  'isDisasterVictim',
  'parentsRelationship',
  'familyProvinceCode',
  'familyAddress',
  'householdSize',
  'householdMonthlyIncome',
  'familyHome',
  'realEstateCount',
  'vehicleCount',
  'hasDisabledOrDependentFamilyMember',
  'disabledOrDependentFamilyMemberDescription',
  'siblingCount',
  'siblingsInUniversity',
  'siblingsInHighSchool',
  'siblingsInPrimarySchool',
  'employment',
  'studentMonthlyIncome',
  'otherNotes',
  'receivesScholarship',
]

function toText(key: string, value: unknown): string {
  if (value === null || value === undefined) return ''
  // Tutarlar Türkçe yazımla (ondalık virgül) gösterilir; parseAmount noktayı binlik ayırıcı sayar
  return amountKeys.has(key) ? String(value).replace('.', ',') : String(value)
}

function parentDraft(parent: ParentInfo | null | undefined): ParentDraft {
  return Object.fromEntries(parentKeys.map((key) => [key, toText(key, parent?.[key])])) as ParentDraft
}

/** Kayıtlı formdan (ya da boş formdan) düzenlenebilir taslak. */
export function toDraft(fields: InfoFormFields | null | undefined): InfoFormDraft {
  const scalars = Object.fromEntries(scalarKeys.map((key) => [key, toText(key, fields?.[key])]))
  return {
    ...scalars,
    mother: parentDraft(fields?.mother),
    father: parentDraft(fields?.father),
    // Beyan her kaydetmede yeniden onaylanır
    declarationAccepted: false,
  } as InfoFormDraft
}

/** "25.000", "25000,50", "25 000" → 25000 / 25000.5. Sayı değilse NaN. */
export function parseAmount(text: string): number {
  const normalized = text.trim().replace(/[\s.]/g, '').replace(',', '.')
  return /^\d+(\.\d{1,2})?$/.test(normalized) ? Number(normalized) : Number.NaN
}

function convert(key: string, text: string): unknown {
  const value = text.trim()
  if (value === '') return null
  if (booleanKeys.has(key)) return value === 'true'
  if (integerKeys.has(key)) return /^\d+$/.test(value) ? Number(value) : Number.NaN
  if (amountKeys.has(key)) return parseAmount(value)
  return value
}

/** Taslağı API isteğine çevirir. Sayıya çevrilemeyen değerler NaN olur; ön kontrol bunları yakalar. */
export function toRequest(draft: InfoFormDraft): InfoFormRequest {
  const scalars = Object.fromEntries(scalarKeys.map((key) => [key, convert(key, draft[key])]))
  const parent = (p: ParentDraft) => Object.fromEntries(parentKeys.map((key) => [key, convert(key, p[key])])) as ParentInfo
  return {
    fields: { ...scalars, mother: parent(draft.mother), father: parent(draft.father) } as InfoFormFields,
    declarationAccepted: draft.declarationAccepted,
  }
}

const requiredLabels: Partial<Record<ScalarKey, string>> = {
  housing: 'Kaldığınız yer',
  hasReportedDisability: 'Bu soru',
  hasUnreportedHealthIssue: 'Bu soru',
  hasChronicCondition: 'Bu soru',
  isMartyrOrVeteranRelative: 'Bu soru',
  grewUpInStateCare: 'Bu soru',
  isNationalAthlete: 'Bu soru',
  isDisasterVictim: 'Bu soru',
  householdSize: 'Hanedeki kişi sayısı',
  householdMonthlyIncome: 'Hanenin aylık toplam geliri',
  familyHome: 'Ailenin oturduğu ev',
  hasDisabledOrDependentFamilyMember: 'Bu soru',
  siblingCount: 'Kardeş sayısı',
  siblingsInUniversity: 'Üniversitede okuyan kardeş sayısı',
  siblingsInHighSchool: 'Lisede okuyan kardeş sayısı',
  siblingsInPrimarySchool: 'İlköğretimde okuyan kardeş sayısı',
  employment: 'Çalışma durumunuz',
  receivesScholarship: 'Bu soru',
}

/**
 * İstemci tarafı ön kontrol: zorunlu alanlar ve sayı biçimi. Anahtarlar sunucunun hata anahtarlarıyla aynıdır
 * ("householdSize", "mother.isAlive"), böylece iki kaynaktan gelen hatalar aynı alanın altında gösterilir.
 */
export function validateDraft(draft: InfoFormDraft, scholarshipCount = 0): Record<string, string> {
  const errors: Record<string, string> = {}
  const request = toRequest(draft)
  const fields = request.fields as Record<string, unknown>

  for (const [key, label] of Object.entries(requiredLabels)) {
    if (fields[key] === null) {
      errors[key] = `${label} zorunludur.`
    }
  }
  for (const [key, value] of Object.entries(fields)) {
    if (typeof value === 'number' && Number.isNaN(value)) {
      errors[key] = 'Geçerli bir sayı girin.'
    }
  }
  for (const prefix of ['mother', 'father'] as const) {
    const parent = request.fields[prefix]!
    if (parent.isAlive === null) {
      errors[`${prefix}.isAlive`] = 'Bu soru zorunludur.'
    }
    for (const key of ['deathYear', 'monthlyIncome'] as const) {
      if (Number.isNaN(parent[key])) {
        errors[`${prefix}.${key}`] = 'Geçerli bir sayı girin.'
      }
    }
  }
  if (fields.hasReportedDisability === true && fields.disabilityPercentage === null) {
    errors.disabilityPercentage = 'Engel oranı zorunludur.'
  }
  if (request.fields.mother?.isAlive === true && request.fields.father?.isAlive === true && fields.parentsRelationship === null) {
    errors.parentsRelationship = 'Anne-babanın durumu zorunludur.'
  }
  // Burs satırları ayrı kaydedilir; "Evet" ise en az bir satır, "Hayır" ise hiç satır olmamalı (sunucu da denetler)
  if (fields.receivesScholarship === true && scholarshipCount === 0) {
    errors.receivesScholarship = 'Aldığınız burs ve kredileri aşağıdaki listeye ekleyin.'
  } else if (fields.receivesScholarship === false && scholarshipCount > 0) {
    errors.receivesScholarship = 'Listede burs satırları var; "Evet"i seçin ya da satırları silin.'
  }
  if (!draft.declarationAccepted) {
    errors.declarationAccepted = 'Bilgilerin doğruluğunu beyan etmeniz gerekiyor.'
  }
  return errors
}

export const kykOptions: { type: ScholarshipType; label: string }[] = [
  { type: 'KykScholarship', label: 'KYK Bursu' },
  { type: 'KykLoan', label: 'KYK Öğrenim Kredisi' },
]

export const kykConflictMessage = 'KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez.'

/** "3.000 TL / ay · burs" */
export function describeScholarship(item: ScholarshipItem): string {
  return `${formatAmount(item.monthlyAmount)} / ay · ${item.isRepayable ? 'kredi (geri ödemeli)' : 'burs (karşılıksız)'}`
}

/** "Evet" / "Hayır" / "—" */
export function yesNo(value: boolean | null | undefined): string {
  return value === true ? 'Evet' : value === false ? 'Hayır' : '—'
}

const tl = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 })

/** 25000 → "25.000 TL" */
export function formatAmount(value: number | null | undefined): string {
  return value === null || value === undefined ? '—' : `${tl.format(value)} TL`
}
