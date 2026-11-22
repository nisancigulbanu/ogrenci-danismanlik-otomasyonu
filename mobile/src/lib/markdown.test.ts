import { markdownBlocks } from './markdown'

describe('markdownBlocks', () => {
  it('başlık, alıntı, madde ve paragrafı ayırır; işaretleri metne katmaz', () => {
    const source = [
      '# Aydınlatma Metni',
      '',
      '> Örnek metindir. **Kesin** metin hukuk birimince hazırlanır.',
      '',
      'Birinci satır',
      'ikinci satır.',
      '- Madde bir',
    ].join('\n')

    expect(markdownBlocks(source)).toEqual([
      { kind: 'heading', text: 'Aydınlatma Metni' },
      { kind: 'quote', text: 'Örnek metindir. Kesin metin hukuk birimince hazırlanır.' },
      { kind: 'paragraph', text: 'Birinci satır ikinci satır.' },
      { kind: 'bullet', text: 'Madde bir' },
    ])
  })

  it('Windows satır sonlarını da işler', () => {
    expect(markdownBlocks('> Not\r\n\r\nMetin')).toEqual([
      { kind: 'quote', text: 'Not' },
      { kind: 'paragraph', text: 'Metin' },
    ])
  })
})
