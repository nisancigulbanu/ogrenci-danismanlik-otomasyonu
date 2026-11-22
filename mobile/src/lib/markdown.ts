/**
 * Aydınlatma metni gibi sunucudan gelen basit Markdown'ı bloklara ayırır (başlık, madde, alıntı, paragraf).
 * Kalın (**...**) işaretleri kaldırılır; HTML işlenmez.
 */
export type MarkdownBlock = { kind: 'heading' | 'bullet' | 'quote' | 'paragraph'; text: string }

export function markdownBlocks(source: string): MarkdownBlock[] {
  const blocks: MarkdownBlock[] = []
  let paragraph: string[] = []
  const flush = () => {
    if (paragraph.length > 0) {
      blocks.push({ kind: 'paragraph', text: clean(paragraph.join(' ')) })
      paragraph = []
    }
  }
  for (const raw of source.split(/\r?\n/)) {
    const line = raw.trim()
    if (line === '') {
      flush()
    } else if (/^#{1,6}\s/.test(line)) {
      flush()
      blocks.push({ kind: 'heading', text: clean(line.replace(/^#{1,6}\s+/, '')) })
    } else if (/^[-*]\s/.test(line)) {
      flush()
      blocks.push({ kind: 'bullet', text: clean(line.replace(/^[-*]\s+/, '')) })
    } else if (/^>\s?/.test(line)) {
      // Web'deki SimpleMarkdown gibi: alıntı ayrı, vurgulu bir blok olur
      flush()
      blocks.push({ kind: 'quote', text: clean(line.replace(/^>\s?/, '')) })
    } else {
      paragraph.push(line)
    }
  }
  flush()
  return blocks
}

function clean(text: string): string {
  return text.replace(/\*\*(.+?)\*\*/g, '$1').replace(/__(.+?)__/g, '$1')
}
