import type { FilterField, StudentFilterCatalog } from '../api/types'
import { formatDate } from './format'

// Özel (dinamik) filtre (8.3). Alan listesi, işlemler, seçenekler ve sınırlar sunucudan gelir (GET
// /api/students/filter-fields); burada yalnızca koşulun okunması, etiketi ve kullanıcının girdisinden koşulun kurulması var.
// Koşul API ile aynı biçimde tutulur: "alan:işlem:değer" (gpa:gt:3.30, birthProvince:in:42,6, age:between:20..25,
// housing:empty). Adres çubuğunda "k" anahtarıyla tekrarlanır; liste ve Excel isteğinde "c" olarak gider.
// Mobilde aynı dosyanın kopyası var (mobile/src/lib/customFilter.ts); değişiklik ikisine de yapılır.

/** Adres çubuğundaki anahtar (tekrarlanır: ?k=gpa:gt:3.30&k=age:gte:25). */
export const conditionParam = 'k'

export interface ParsedCondition {
  raw: string
  field: FilterField
  op: string
  /** API biçiminde değerler: sayı noktalı, tarih yyyy-MM-dd, evet/hayır true/false, seçenek değeri */
  values: string[]
}

/** Koşulu çözer; alan ya da işlem katalogda yoksa null (etiket ham metinle gösterilir, sunucu hatayı söyler). */
export function parseCondition(raw: string, catalog: StudentFilterCatalog | undefined): ParsedCondition | null {
  if (!catalog) return null
  const [key, op, ...rest] = raw.split(':')
  const field = catalog.fields.find((f) => f.key === key)
  if (!field || !op || !field.operators.includes(op)) return null
  const text = rest.join(':')
  const values = op === 'empty' ? [] : op === 'between' ? text.split('..') : op === 'in' || op === 'nin' ? text.split(',') : [text]
  return { raw, field, op, values: values.map((v) => v.trim()).filter(Boolean) }
}

function formatNumber(field: FilterField, value: string): string {
  const number = Number(value)
  if (!Number.isFinite(number)) return value
  // GANO "3,30" (iki basamak), tutarlar "20.000 ₺", oranlar "%40"
  const text = number.toLocaleString('tr-TR', {
    minimumFractionDigits: field.unit ? 0 : field.decimals,
    maximumFractionDigits: field.decimals,
  })
  if (field.unit === '%') return `%${text}`
  if (field.unit === '₺') return `${text} ₺`
  return text
}

/** Değerin ekrandaki hali: "3,30", "14 Eki 2026", "Evet", "Konya". */
export function formatConditionValue(field: FilterField, value: string): string {
  switch (field.type) {
    case 'Number':
      return formatNumber(field, value)
    case 'Date':
      return /^\d{4}-\d{2}-\d{2}$/.test(value) ? formatDate(value) : value
    case 'Boolean':
      return value === 'true' ? 'Evet' : value === 'false' ? 'Hayır' : value
    default:
      return field.options?.find((o) => o.value === value)?.label ?? value
  }
}

/** Etiket metni: "GANO > 3,30", "Yaş: 20 – 25 arası", "Doğum yeri (il): Konya, Ankara", "Kaldığı yer: cevaplanmamış". */
export function conditionLabel(raw: string, catalog: StudentFilterCatalog | undefined): string {
  const c = parseCondition(raw, catalog)
  if (!c) return raw
  const { field, op, values } = c
  const show = (v: string) => formatConditionValue(field, v)
  switch (op) {
    case 'empty':
      return `${field.label}: cevaplanmamış`
    case 'between':
      return `${field.label}: ${show(values[0] ?? '')} – ${show(values[1] ?? values[0] ?? '')} arası`
    case 'in':
      return `${field.label}: ${values.map(show).join(', ')}`
    case 'nin':
      return `${field.label}: ${values.map(show).join(', ')} dışında`
    default:
      if (field.type === 'Boolean') return `${field.label}: ${show(values[0] ?? '')}`
      return `${field.label} ${catalog!.operators.find((o) => o.key === op)?.label ?? op} ${show(values[0] ?? '')}`
  }
}

/** Koşul penceresinin girdileri (metin olarak; sayı Türkçe yazılabilir: "3,30"). */
export interface ConditionDraft {
  field: string
  op: string
  value: string
  value2: string
  choices: string[]
}

/** Alan seçilince: ilk işlem, evet/hayır için "Evet" hazır. */
export function emptyDraft(field: FilterField | undefined): ConditionDraft {
  return { field: field?.key ?? '', op: field?.operators[0] ?? '', value: field?.type === 'Boolean' ? 'true' : '', value2: '', choices: [] }
}

/** Var olan koşulu düzenlemek için girdilere çevirir (sayılar Türkçe virgülle). */
export function draftFromCondition(c: ParsedCondition): ConditionDraft {
  const text = (v: string | undefined) => (v === undefined ? '' : c.field.type === 'Number' ? v.replace('.', ',') : v)
  if (c.op === 'in' || c.op === 'nin') return { field: c.field.key, op: c.op, value: '', value2: '', choices: c.values }
  return { field: c.field.key, op: c.op, value: text(c.values[0]), value2: text(c.values[1]), choices: [] }
}

function rangeText(field: FilterField): string {
  const n = (v: number | null) => (v === null ? '' : v.toLocaleString('tr-TR'))
  return `${n(field.min)} ile ${n(field.max)}`
}

/** Türkçe yazılmış sayıyı API biçimine çevirir ve doğrular ("3,30" → "3.30"; tutarlarda "20.000" → "20000"). */
function numberValue(field: FilterField, text: string): { value?: string; error?: string } {
  let t = text.trim().replace(/\s/g, '')
  if (!t) return { error: `${field.label} için bir değer girin.` }
  if (field.unit === '₺') t = t.replace(/\.(?=\d{3}(?:\D|$))/g, '')
  t = t.replace(',', '.')
  const pattern = field.decimals > 0 ? new RegExp(`^-?\\d+(?:\\.\\d{1,${field.decimals}})?$`) : /^-?\d+$/
  if (!pattern.test(t)) {
    return {
      error:
        field.decimals > 0
          ? `${field.label} en fazla ${field.decimals} ondalık basamaklı bir sayı olmalıdır.`
          : `${field.label} tam sayı olmalıdır.`,
    }
  }
  const number = Number(t)
  if ((field.min !== null && number < field.min) || (field.max !== null && number > field.max)) {
    return { error: `${field.label} ${rangeText(field)} arasında olmalıdır.` }
  }
  return { value: t }
}

function dateValue(field: FilterField, text: string): { value?: string; error?: string } {
  const t = text.trim()
  if (!t) return { error: `${field.label} için bir tarih seçin.` }
  return /^\d{4}-\d{2}-\d{2}$/.test(t) && !Number.isNaN(Date.parse(`${t}T00:00:00Z`))
    ? { value: t }
    : { error: `${field.label} için geçerli bir tarih girin.` }
}

/** Girdilerden koşul metnini kurar; hata varsa Türkçe mesaj (sunucu da aynı kuralları denetler). */
export function buildCondition(draft: ConditionDraft, catalog: StudentFilterCatalog): { raw?: string; error?: string } {
  const field = catalog.fields.find((f) => f.key === draft.field)
  if (!field) return { error: 'Bir alan seçin.' }
  const op = draft.op
  if (!field.operators.includes(op)) return { error: 'Bir işlem seçin.' }
  if (op === 'empty') return { raw: `${field.key}:empty` }
  if (op === 'in' || op === 'nin') {
    return draft.choices.length === 0 ? { error: 'En az bir seçenek seçin.' } : { raw: `${field.key}:${op}:${draft.choices.join(',')}` }
  }
  if (field.type === 'Boolean') {
    return draft.value === 'true' || draft.value === 'false' ? { raw: `${field.key}:${op}:${draft.value}` } : { error: 'Evet ya da Hayır seçin.' }
  }
  const read = (text: string) => (field.type === 'Date' ? dateValue(field, text) : numberValue(field, text))
  const first = read(draft.value)
  if (first.error) return first
  if (op !== 'between') return { raw: `${field.key}:${op}:${first.value}` }
  const second = read(draft.value2)
  if (second.error) return second
  const bigger = field.type === 'Date' ? first.value! > second.value! : Number(first.value) > Number(second.value)
  if (bigger) return { error: 'Alt sınır üst sınırdan büyük olamaz.' }
  return { raw: `${field.key}:between:${first.value}..${second.value}` }
}

/** Alanları gruplarına göre (katalog sırasıyla). */
export function groupFields(fields: FilterField[]): { group: string; fields: FilterField[] }[] {
  const groups: { group: string; fields: FilterField[] }[] = []
  for (const field of fields) {
    const last = groups.find((g) => g.group === field.group)
    if (last) last.fields.push(field)
    else groups.push({ group: field.group, fields: [field] })
  }
  return groups
}
