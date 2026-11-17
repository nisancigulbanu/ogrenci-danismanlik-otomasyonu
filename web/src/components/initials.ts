/** Unvan kelimeleri baş harf hesabında atlanır ("Dr. Öğr. Üyesi Ayşe Kaya" -> "AK"). */
const TITLE_WORDS = new Set(['prof.', 'doç.', 'dr.', 'öğr.', 'üyesi', 'arş.', 'gör.'])

/** Ad-soyad baş harfleri; Türkçe büyük harf kuralıyla ("ışık" -> "I", "irem" -> "İ"). */
export function initialsOf(name: string): string {
  const words = name.split(/\s+/).filter((word) => word.length > 0 && !TITLE_WORDS.has(word.toLocaleLowerCase('tr-TR')))
  const picked = words.length > 1 ? [words[0], words[words.length - 1]] : words
  return picked.map((word) => word[0].toLocaleUpperCase('tr-TR')).join('')
}
