export const positiveId = n => Number.isSafeInteger(n) && n > 0
export const filterKey = (status,modelId,q,page,size) => JSON.stringify([status,modelId,q,page,size])
export const sameScope = (a,b) => !!a && !!b && a.org===b.org && a.route===b.route && a.credential===b.credential
export const currentTicket = (ticket,epoch,scope,key) => !!ticket && ticket.epoch===epoch && sameScope(ticket.scope,scope) && ticket.key===key
export function exactLookup(items) {
  return Array.isArray(items) && items.every(x => x && positiveId(x.id)) && new Set(items.map(x=>x.id)).size===items.length ? items : null
}
export function exactExistingPage(data,requestPage,requestSize,status='',modelId='') {
  if (!data || !positiveId(requestPage) || !positiveId(requestSize) || !Number.isSafeInteger(data.total) || data.total<0) return null
  const size=Math.min(requestSize,100), pages=Math.max(1,Math.ceil(data.total/size)), page=Math.min(requestPage,pages)
  const count=Math.min(size,Math.max(0,data.total-(page-1)*size))
  if (data.page!==page || data.pageSize!==size || data.totalPages!==pages || !exactLookup(data.items) || data.items.length!==count) return null
  if (!data.items.every(x=>positiveId(x.leadId)&&positiveId(x.modelId)&&Number.isSafeInteger(x.status)&&typeof x.statusText==='string'&&typeof x.scheduledAt==='string')) return null
  if (status!=='' && (!Number.isSafeInteger(Number(status)) || data.items.some(x=>x.status!==Number(status)))) return null
  if (modelId!=='' && (!positiveId(Number(modelId)) || data.items.some(x=>x.modelId!==Number(modelId)))) return null
  return data
}
export const currentRow = (page,row) => !!row && positiveId(row.id) && !!page && page.items.find(x=>x.id===row.id)===row
export function recordedPageCounts(rows) {
  const counts=[0,0,0,0,0]
  for (const row of rows) counts[row.status>=0&&row.status<=3?row.status:4]++
  return counts
}
