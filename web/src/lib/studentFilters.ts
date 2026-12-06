import type { BloodType, InfoFormStatus } from '../api/types'

// Öğrenci listesinin bilgi formu, burs ve puan filtreleri (5.8). Seçimler adres çubuğunda Türkçe anahtarlarla tutulur
// (bağlantı paylaşılabilir, geri dönünce kaybolmaz); burada API parametrelerine çevrilir. Bilinmeyen değer yok sayılır.

export interface AdvancedFilterParams {
  advisorId?: number
  formStatus?: InfoFormStatus
  martyrOrVeteranRelative?: boolean
  birthProvinceCode?: number
  familyProvinceCode?: number
  reportedDisability?: boolean
  unreportedHealthIssue?: boolean
  bloodType?: BloodType
  scholarship?: 'any' | 'none' | 'kyk'
  scoreMin?: number
  needsMealScholarship?: boolean
  gpaMin?: number
}

export const yesNoOptions: Record<string, { label: string; value?: boolean }> = {
  '': { label: 'Tümü' },
  evet: { label: 'Evet', value: true },
  hayir: { label: 'Hayır', value: false },
}

/** Formun durumu (8.2): gönderildi / taslak / açılmadı. */
export const formStatusFilters: Record<string, { label: string; chip?: string; value?: InfoFormStatus }> = {
  '': { label: 'Tümü' },
  gonderildi: { label: 'Gönderildi', chip: 'Form gönderilmiş', value: 'Submitted' },
  taslak: { label: 'Taslak', chip: 'Form taslakta', value: 'Draft' },
  acilmadi: { label: 'Açılmadı', chip: 'Form açılmamış', value: 'NotStarted' },
}

/** Yalnızca "evet" anlamlı olan işaretler (onay kutusu): şehit/gazi yakını, resmi/gayriresmi engel. */
export const flagValue = 'evet'

export const bloodTypeFilters: Record<string, { label: string; value?: BloodType }> = {
  '': { label: 'Tümü' },
  'a+': { label: 'A Rh+', value: 'APositive' },
  'a-': { label: 'A Rh-', value: 'ANegative' },
  'b+': { label: 'B Rh+', value: 'BPositive' },
  'b-': { label: 'B Rh-', value: 'BNegative' },
  'ab+': { label: 'AB Rh+', value: 'AbPositive' },
  'ab-': { label: 'AB Rh-', value: 'AbNegative' },
  '0+': { label: '0 Rh+', value: 'ZeroPositive' },
  '0-': { label: '0 Rh-', value: 'ZeroNegative' },
}

export const scholarshipFilters: Record<string, { label: string; value?: 'any' | 'none' | 'kyk' }> = {
  '': { label: 'Tümü' },
  aliyor: { label: 'Burs/kredi alanlar', value: 'any' },
  almiyor: { label: 'Burs/kredi almayanlar', value: 'none' },
  kyk: { label: 'KYK bursu ya da kredisi alanlar', value: 'kyk' },
}

/** Adres çubuğu anahtarları (bilgi formu, burs ve puan filtreleri); "Daha fazla filtre" paneli bunlardan biri doluysa açık başlar. */
export const advancedKeys = [
  'form',
  'sehitGazi',
  'dogumIli',
  'aileIli',
  'resmiEngel',
  'gayriresmiEngel',
  'kanGrubu',
  'burs',
  'puan',
  'yemekBursu',
  'ganoMin',
] as const

function positiveInt(text: string | null, max: number): number | undefined {
  if (!text || !/^\d+$/.test(text)) return undefined
  const value = Number(text)
  return value >= 0 && value <= max ? value : undefined
}

/** "3,5" ya da "3.5" → 3.5 (0–4); geçersizse yok sayılır. */
export function parseGpa(text: string | null): number | undefined {
  if (!text) return undefined
  const value = Number(text.trim().replace(',', '.'))
  return Number.isFinite(value) && value >= 0 && value <= 4 && /^\d(?:[.,]\d{1,2})?$/.test(text.trim()) ? value : undefined
}

/** Adres çubuğu → API parametreleri. */
export function advancedParams(params: URLSearchParams): AdvancedFilterParams {
  const flag = (key: string) => (params.get(key) === flagValue ? true : undefined)
  const yesNo = (key: string) => yesNoOptions[params.get(key) ?? '']?.value
  const province = (key: string) => {
    const code = positiveInt(params.get(key), 81)
    return code && code >= 1 ? code : undefined
  }
  const advisor = positiveInt(params.get('danisman'), Number.MAX_SAFE_INTEGER)
  return {
    advisorId: advisor && advisor > 0 ? advisor : undefined,
    formStatus: formStatusFilters[params.get('form') ?? '']?.value,
    martyrOrVeteranRelative: flag('sehitGazi'),
    birthProvinceCode: province('dogumIli'),
    familyProvinceCode: province('aileIli'),
    reportedDisability: flag('resmiEngel'),
    unreportedHealthIssue: flag('gayriresmiEngel'),
    bloodType: bloodTypeFilters[params.get('kanGrubu') ?? '']?.value,
    scholarship: scholarshipFilters[params.get('burs') ?? '']?.value,
    scoreMin: positiveInt(params.get('puan'), 100),
    needsMealScholarship: yesNo('yemekBursu'),
    gpaMin: parseGpa(params.get('ganoMin')),
  }
}

/** Seçili filtrelerin kısa etiketleri ("Doğum yeri: Ankara"); kaldırma düğmeleri için anahtarla birlikte. */
export function activeFilterChips(
  params: URLSearchParams,
  names: { province: (code: number) => string | undefined; advisor: (id: number) => string | undefined },
): { key: string; label: string }[] {
  const p = advancedParams(params)
  const chips: { key: string; label: string }[] = []
  if (p.advisorId) chips.push({ key: 'danisman', label: `Danışman: ${names.advisor(p.advisorId) ?? p.advisorId}` })
  if (p.formStatus) chips.push({ key: 'form', label: formStatusFilters[params.get('form')!].chip! })
  if (p.martyrOrVeteranRelative) chips.push({ key: 'sehitGazi', label: 'Şehit/gazi yakını' })
  if (p.birthProvinceCode) chips.push({ key: 'dogumIli', label: `Doğum yeri: ${names.province(p.birthProvinceCode) ?? p.birthProvinceCode}` })
  if (p.familyProvinceCode) chips.push({ key: 'aileIli', label: `Ailenin ili: ${names.province(p.familyProvinceCode) ?? p.familyProvinceCode}` })
  if (p.reportedDisability) chips.push({ key: 'resmiEngel', label: 'Resmi (raporlu) engelli' })
  if (p.unreportedHealthIssue) chips.push({ key: 'gayriresmiEngel', label: 'Gayriresmi engelli' })
  if (p.bloodType) chips.push({ key: 'kanGrubu', label: `Kan grubu: ${bloodTypeFilters[params.get('kanGrubu')!].label}` })
  if (p.scholarship) chips.push({ key: 'burs', label: scholarshipFilters[params.get('burs')!].label })
  if (p.scoreMin !== undefined) chips.push({ key: 'puan', label: `Burs puanı en az ${p.scoreMin}` })
  if (p.needsMealScholarship !== undefined)
    chips.push({ key: 'yemekBursu', label: p.needsMealScholarship ? 'Yemek bursu ihtiyacı var' : 'Yemek bursu ihtiyacı yok' })
  if (p.gpaMin !== undefined) chips.push({ key: 'ganoMin', label: `GANO en az ${p.gpaMin.toFixed(2)}` })
  return chips
}
