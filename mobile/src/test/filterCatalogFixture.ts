import type { FilterField, StudentFilterCatalog } from '../api/types'

// Özel filtre (8.3) testleri için sunucudaki kataloğun küçük bir kopyası: her türden birkaç alan.

const number = (key: string, label: string, group: string, min: number, max: number, decimals = 0, unit: string | null = null, empty = false, isObis = false): FilterField => ({
  key,
  label,
  group,
  isObis,
  type: 'Number',
  operators: ['eq', 'ne', 'gt', 'gte', 'lt', 'lte', 'between', ...(empty ? ['empty'] : [])],
  options: null,
  min,
  max,
  decimals,
  unit,
})

export const filterCatalog: StudentFilterCatalog = {
  fields: [
    number('gpa', 'GANO', 'OBS', 0, 4, 2, null, false, true),
    { key: 'enrolledOn', label: 'Kayıt tarihi', group: 'OBS', isObis: true, type: 'Date', operators: ['eq', 'ne', 'gt', 'gte', 'lt', 'lte', 'between'], options: null, min: null, max: null, decimals: 0, unit: null },
    number('age', 'Yaş', 'Bilgi formu — kişisel', 15, 100, 0, 'yaş', true),
    {
      key: 'birthProvince',
      label: 'Doğum yeri (il)',
      group: 'Bilgi formu — kişisel',
      isObis: false,
      type: 'Choice',
      operators: ['in', 'nin', 'empty'],
      // 12'den fazla seçenek: pencerede "Seçenek ara" kutusu çıkar
      options: [
        ...Array.from({ length: 13 }, (_, i) => i + 1).map((code) => ({ value: String(code), label: code === 6 ? 'Ankara' : `İl ${code}` })),
        { value: '42', label: 'Konya' },
      ],
      min: null,
      max: null,
      decimals: 0,
      unit: null,
    },
    {
      key: 'housing',
      label: 'Kaldığı yer',
      group: 'Bilgi formu — kişisel',
      isObis: false,
      type: 'Choice',
      operators: ['in', 'nin', 'empty'],
      options: [
        { value: 'KykDormitory', label: 'KYK yurdu' },
        { value: 'StudentHouse', label: 'Öğrenci evi' },
      ],
      min: null,
      max: null,
      decimals: 0,
      unit: null,
    },
    number('disabilityPercentage', 'Engel oranı', 'Bilgi formu — sağlık', 0, 100, 0, '%', true),
    number('householdIncome', 'Aile aylık geliri', 'Bilgi formu — aile ve ekonomik durum', 0, 10_000_000, 2, '₺', true),
    {
      key: 'ownsCar',
      label: 'Araba',
      group: 'Bilgi formu — aile ve ekonomik durum',
      isObis: false,
      type: 'Boolean',
      operators: ['eq'],
      options: [
        { value: 'true', label: 'Evet' },
        { value: 'false', label: 'Hayır' },
      ],
      min: null,
      max: null,
      decimals: 0,
      unit: null,
    },
    number('scholarshipScore', 'Burs puanı', 'Form ve burs', 0, 120),
  ],
  operators: [
    { key: 'eq', label: '=' },
    { key: 'ne', label: '≠' },
    { key: 'gt', label: '>' },
    { key: 'gte', label: '≥' },
    { key: 'lt', label: '<' },
    { key: 'lte', label: '≤' },
    { key: 'between', label: 'arasında' },
    { key: 'in', label: 'şunlardan biri' },
    { key: 'nin', label: 'şunlardan biri değil' },
    { key: 'empty', label: 'cevaplanmamış' },
  ],
  maxConditions: 10,
}
