/** Sunucunun sayfalı yanıtı (page, pageSize, totalCount). */
interface PageInfo {
  page: number
  pageSize: number
  totalCount: number
}

/** "Daha fazla göster" için sonraki sayfa numarası; son sayfadaysa undefined (react-query: başka sayfa yok). */
export function nextPageParam(last: PageInfo): number | undefined {
  return last.page * last.pageSize < last.totalCount ? last.page + 1 : undefined
}
