import type { ReactNode } from 'react'
import styles from './SimpleMarkdown.module.css'

/**
 * KVKK metni gibi basit Markdown içerikleri için küçük, güvenli bir gösterici.
 * Desteklenen: # / ## başlık, "- " madde, "> " alıntı, **kalın**, paragraf.
 * HTML olarak yorumlanmaz (innerHTML kullanılmaz); böylece metin içine kod gömülemez.
 */
export function SimpleMarkdown({ source }: { source: string }) {
  const blocks: ReactNode[] = []
  let listItems: string[] = []

  const flushList = () => {
    if (listItems.length > 0) {
      blocks.push(
        <ul key={blocks.length}>
          {listItems.map((item, i) => (
            <li key={i}>{inline(item)}</li>
          ))}
        </ul>,
      )
      listItems = []
    }
  }

  for (const rawLine of source.split(/\r?\n/)) {
    const line = rawLine.trim()
    if (line.startsWith('- ')) {
      listItems.push(line.slice(2))
      continue
    }
    flushList()
    if (line === '') continue
    if (line.startsWith('## ')) blocks.push(<h3 key={blocks.length}>{inline(line.slice(3))}</h3>)
    else if (line.startsWith('# ')) blocks.push(<h2 key={blocks.length}>{inline(line.slice(2))}</h2>)
    else if (line.startsWith('> ')) blocks.push(<blockquote key={blocks.length}>{inline(line.slice(2))}</blockquote>)
    else blocks.push(<p key={blocks.length}>{inline(line)}</p>)
  }
  flushList()

  return <div className={styles.markdown}>{blocks}</div>
}

/** **kalın** kısımları <strong> yapar. */
function inline(text: string): ReactNode[] {
  return text.split(/(\*\*[^*]+\*\*)/g).map((part, i) =>
    part.startsWith('**') && part.endsWith('**') ? <strong key={i}>{part.slice(2, -2)}</strong> : part,
  )
}
