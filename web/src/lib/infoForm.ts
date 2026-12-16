import type {
  BloodType,
  EducationLevel,
  FamilyHome,
  InfoFormFields,
  InfoFormRequest,
  InfoFormStatus,
  ParentInfo,
  ParentsRelationship,
  ScholarshipItem,
  ScholarshipType,
  StudentEmployment,
  StudentHousing,
} from '../api/types'

// Öğrenci bilgi formu (5.4; fakülte formu TF-ÖİŞL-13 ile aynı hâli 6.1): seçenek etiketleri, form taslağı ↔ API
// dönüşümü ve istemci tarafı ön kontrol. Asıl doğrulama sunucudadır; buradaki kontrol yalnızca hızlı geri bildirim içindir.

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
// Fakülte formundaki sırayla ve ifadelerle
export const familyHomeLabels: Record<FamilyHome, string> = {
  Owned: 'Kendi evi',
  RentFree: 'Lojman, kira ödemeden oturulan yakının evi',
  Mortgaged: 'Kredi ödemeli kendi evi',
  Rented: 'Kira',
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
export const studentEmploymentLabels: Record<StudentEmployment, string> = {
  None: 'Çalışmıyorum',
  PartTime: 'Yarı zamanlı (part-time) çalışıyorum',
  FullTimeInsured: 'Sigortalı tam zamanlı çalışıyorum',
}

/** Ailenin yaşadığı ülke Türkiye ise il (81 il), değilse o ülkenin şehir listesi sorulur. */
export const turkeyCode = 'TR'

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
  'siblingsInUniversityInCity',
  'siblingsInUniversityOutOfCity',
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
  'hasDisabledFamilyMember',
  'disabledFamilyMemberIsMother',
  'disabledFamilyMemberIsFather',
  'disabledFamilyMemberIsSibling',
  'ownsSummerHouse',
  'ownsShop',
  'ownsRentalHouse',
  'ownsCar',
  'isAlive',
  'hasSocialSecurity',
  'receivesScholarship',
])

const parentKeys: (keyof ParentInfo)[] = [
  'fullName',
  'phone',
  'occupation',
  'hasSocialSecurity',
  'workplace',
  'monthlyIncome',
  'education',
  'isAlive',
  'deathYear',
]
// Fakülte formunun sırası, ardından burs değerlendirme alanları
const scalarKeys: ScalarKey[] = [
  'nationalId',
  'bloodType',
  'mobilePhone',
  'personalEmail',
  'birthProvinceCode',
  'birthDate',
  'nationality',
  'housing',
  'housingOtherDescription',
  'familyCountryCode',
  'familyProvinceCode',
  'familyCity',
  'familyAddress',
  'familyPhone',
  'highSchool',
  'hasReportedDisability',
  'disabilityPercentage',
  'disabilityDescription',
  'hasChronicCondition',
  'chronicConditionDescription',
  'isMartyrOrVeteranRelative',
  'grewUpInStateCare',
  'parentsRelationship',
  'hasDisabledFamilyMember',
  'disabledFamilyMemberIsMother',
  'disabledFamilyMemberIsFather',
  'disabledFamilyMemberIsSibling',
  'disabledSiblingDescription',
  'householdMonthlyIncome',
  'familyHome',
  'ownsSummerHouse',
  'ownsShop',
  'ownsRentalHouse',
  'ownsCar',
  'siblingsInPrimarySchool',
  'siblingsInHighSchool',
  'siblingsInUniversityInCity',
  'siblingsInUniversityOutOfCity',
  'siblingCount',
  'receivesScholarship',
  'employment',
  'studentMonthlyIncome',
  'householdSize',
  'realEstateCount',
  'vehicleCount',
  'hasUnreportedHealthIssue',
  'unreportedHealthIssueDescription',
  'isNationalAthlete',
  'isDisasterVictim',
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
  // Ülke sorulmadan önce kaydedilen formlar ve yeni formlar Türkiye ile açılır (salı revizyonu, madde 1)
  if (scalars.familyCountryCode === '') scalars.familyCountryCode = turkeyCode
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

/** T.C. kimlik no: 11 hane, ilki 0 değil, 10. ve 11. haneler algoritmaya uygun (sunucudaki kuralın aynısı). */
export function isValidNationalId(value: string): boolean {
  if (!/^[1-9]\d{10}$/.test(value)) return false
  const d = [...value].map(Number)
  const odd = d[0] + d[2] + d[4] + d[6] + d[8]
  const even = d[1] + d[3] + d[5] + d[7]
  const tenth = (((odd * 7 - even) % 10) + 10) % 10
  const eleventh = d.slice(0, 10).reduce((a, b) => a + b, 0) % 10
  return d[9] === tenth && d[10] === eleventh
}

/**
 * İstemci tarafı biçim kontrolü (taslak kaydından önce; 8.2): sayıya çevrilemeyen değerler ve T.C. kimlik no.
 * Boş alan serbesttir; hangi alanların zorunlu olduğu ve doluluk yüzdesi sunucudan gelir (InfoFormCompletion).
 * Anahtarlar sunucunun hata anahtarlarıyla aynıdır ("householdSize", "mother.deathYear"), böylece iki kaynaktan gelen
 * hatalar aynı alanın altında gösterilir.
 */
export function validateFormat(draft: InfoFormDraft): Record<string, string> {
  const errors: Record<string, string> = {}
  const request = toRequest(draft)
  const fields = request.fields as Record<string, unknown>

  for (const [key, value] of Object.entries(fields)) {
    if (typeof value === 'number' && Number.isNaN(value)) {
      errors[key] = 'Geçerli bir sayı girin.'
    }
  }
  for (const prefix of ['mother', 'father'] as const) {
    const parent = request.fields[prefix]!
    for (const key of ['deathYear', 'monthlyIncome'] as const) {
      if (Number.isNaN(parent[key])) {
        errors[`${prefix}.${key}`] = 'Geçerli bir sayı girin.'
      }
    }
  }
  if (typeof fields.nationalId === 'string' && !isValidNationalId(fields.nationalId)) {
    errors.nationalId = 'Geçerli bir T.C. kimlik numarası girin (11 hane).'
  }
  return errors
}

/**
 * Göndermeden önceki ön kontrol: biçim + burs cevabının satırlarla tutarlılığı + beyan. Zorunlu alanların doluluğu
 * sunucunun yüzdesiyle denetlenir ("Formu gönder" %100'de açılır); asıl doğrulama yine sunucudadır.
 */
export function validateSubmit(draft: InfoFormDraft, scholarshipCount = 0): Record<string, string> {
  const errors = validateFormat(draft)
  const receives = toRequest(draft).fields.receivesScholarship
  // Burs satırları ayrı kaydedilir; "Evet" ise en az bir satır, "Hayır" ise hiç satır olmamalı (sunucu da denetler)
  if (receives === true && scholarshipCount === 0) {
    errors.receivesScholarship = 'Aldığınız burs ve kredileri aşağıdaki listeye ekleyin.'
  } else if (receives === false && scholarshipCount > 0) {
    errors.receivesScholarship = 'Listede burs satırları var; "Evet"i seçin ya da satırları silin.'
  }
  if (!draft.declarationAccepted) {
    errors.declarationAccepted = 'Bilgilerin doğruluğunu beyan etmeniz gerekiyor.'
  }
  return errors
}

// ---- Adım adım form (8.2) ----

/** Formun adımları; 1–5 sunucudaki InfoFormCompletion adımlarıyla aynıdır, 6 özet ve gönderimdir. */
export const infoFormSteps = [
  'Kimlik ve iletişim',
  'Adres, sağlık ve özel durumlar',
  'Anne-baba',
  'Aile ve ekonomik durum',
  'Burs değerlendirme',
  'Özet ve gönder',
] as const
export const summaryStep = infoFormSteps.length

const stepTwoKeys = new Set<string>([
  'housing',
  'housingOtherDescription',
  'familyAddress',
  'familyCountryCode',
  'familyProvinceCode',
  'familyCity',
  'familyPhone',
  'highSchool',
  'hasReportedDisability',
  'disabilityPercentage',
  'disabilityDescription',
  'hasChronicCondition',
  'chronicConditionDescription',
  'isMartyrOrVeteranRelative',
  'grewUpInStateCare',
])
const stepFourKeys = new Set<string>([
  'hasDisabledFamilyMember',
  'disabledFamilyMemberIsMother',
  'disabledFamilyMemberIsFather',
  'disabledFamilyMemberIsSibling',
  'disabledSiblingDescription',
  'householdMonthlyIncome',
  'familyHome',
  'ownsSummerHouse',
  'ownsShop',
  'ownsRentalHouse',
  'ownsCar',
  'siblingsInPrimarySchool',
  'siblingsInHighSchool',
  'siblingsInUniversityInCity',
  'siblingsInUniversityOutOfCity',
  'siblingCount',
])
const stepOneKeys = new Set<string>([
  'nationalId',
  'bloodType',
  'mobilePhone',
  'personalEmail',
  'birthProvinceCode',
  'birthDate',
  'nationality',
])

/** Hata anahtarının bulunduğu adım (sunucu hataları başka adımdaki alana ait olabilir). */
export function stepOfKey(key: string): number {
  if (stepOneKeys.has(key)) return 1
  if (stepTwoKeys.has(key)) return 2
  if (key.startsWith('mother.') || key.startsWith('father.') || key === 'parentsRelationship') return 3
  if (stepFourKeys.has(key)) return 4
  if (key === 'declarationAccepted') return summaryStep
  return 5
}

export const infoFormStatusLabels: Record<InfoFormStatus, string> = {
  Submitted: 'Gönderildi',
  Draft: 'Taslak',
  NotStarted: 'Açılmadı',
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
