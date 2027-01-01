import { ShowroomPending } from '../components/showroomMotion.jsx'
import React, { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { api, fmtDateTime, TD_STATUSES, getClientApiKey } from '../api'
import { Badge, ConfirmModal, Pagination } from '../components/Common'
import { TestDriveFormModal } from './LeadDetailPage'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'
import { exactLookup, exactExistingPage, currentRow, recordedPageCounts, filterKey, sameScope, currentTicket } from './testDriveWorkspaceModel.mjs'
import './test-drive-workspace.css'

export default function TestDrivesPage({ orgVersion, notify }) {
  const location = useLocation()
  const route = location.pathname + location.search + location.hash
  const outerOwner = window.location.pathname + window.location.search
  const routeKey = location.key + '|' + outerOwner + '|' + route
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [modelId, setModelId] = useState('')
  const [q, setQ] = useState('')
  const [appliedQ, setAppliedQ] = useState('')
  const [refresh, setRefresh] = useState(0)
  const [lookupRefresh, setLookupRefresh] = useState(0)
  const [listState, setListState] = useState('loading')
  const [lookupState, setLookupState] = useState('loading')
  const [modalTd, setModalTd] = useState(null)
  const [deleteTarget, setDeleteTarget] = useState(null)
  const listRef = useRef({ epoch: 0 })
  const lookupRef = useRef({ epoch: 0 })
  const modalRef = useRef(null)
  const deleteRef = useRef(null)
  const renderRef = useRef(null)
  const key = filterKey(status,modelId,appliedQ,page,pageSize)
  renderRef.current = {orgVersion, route, routeKey, outerOwner, path:location.pathname, key, dirty:q!==appliedQ}
  function liveScope() {
    const cur = renderRef.current
    try {
      const credential = getClientApiKey() || ''
      if (document.hidden || window.location.hash !== '#' + cur.route || cur.path !== '/test-drives' || window.location.pathname + window.location.search !== cur.outerOwner ||
          (localStorage.getItem('minishowroom_api_key') || '') !== credential) return null
      return {org:cur.orgVersion, route:cur.routeKey, credential}
    } catch { return null }
  }
  function closeModal() { modalRef.current=null; setModalTd(null) }
  function closeDelete() { deleteRef.current=null; setDeleteTarget(null) }
  function invalidateList(state) {
    listRef.current.controller?.abort()
    listRef.current = {epoch:listRef.current.epoch+1}
    setListState(state)
    closeModal(); closeDelete()
  }
  function invalidateLookups(state) {
    lookupRef.current.controller?.abort()
    lookupRef.current = {epoch:lookupRef.current.epoch+1}
    setLookupState(state)
    closeModal()
  }
  const listCurrent = ticket => !renderRef.current.dirty && ticket===listRef.current.ticket &&
    currentTicket(ticket,listRef.current.epoch,liveScope(),renderRef.current.key)
  const lookupCurrent = ticket => ticket===lookupRef.current.ticket &&
    currentTicket(ticket,lookupRef.current.epoch,liveScope(),'options')
  const activeList = listCurrent(listRef.current.ticket) ? listRef.current.ticket?.data : null
  const activeLookups = lookupCurrent(lookupRef.current.ticket) ? lookupRef.current.ticket?.data : null
  const rows = activeList?.items ?? []
  const models = activeLookups?.models ?? []
  const leads = activeLookups?.leads ?? []
  const total = activeList?.total ?? 0
  const totalPages = activeList?.totalPages ?? 1
  const shownPage = activeList?.page ?? page

  useLayoutEffect(() => {
    invalidateList('loading'); invalidateLookups('loading')
    return () => {
      listRef.current.controller?.abort(); lookupRef.current.controller?.abort()
      listRef.current={epoch:listRef.current.epoch+1}; lookupRef.current={epoch:lookupRef.current.epoch+1}
      modalRef.current=null; deleteRef.current=null
    }
  }, [orgVersion,routeKey])

  useEffect(() => {
    const held = () => { invalidateList('held'); invalidateLookups('held') }
    const visibility = () => { if (document.hidden) held() }
    const authChanged = () => held()
    const storage = e => { if (e.key===null || e.key==='minishowroom_api_key') held() }
    const routeChanged = () => { if (!liveScope()) held() }
    const check = () => {
      const scope=liveScope(), a=listRef.current.ticket, b=lookupRef.current.ticket
      if ((a&&!sameScope(a.scope,scope))||(b&&!sameScope(b.scope,scope))) held()
    }
    window.addEventListener('vina:auth-changed',authChanged)
    window.addEventListener('storage',storage)
    window.addEventListener('pagehide',held)
    window.addEventListener('hashchange',routeChanged)
    window.addEventListener('popstate',routeChanged)
    document.addEventListener('visibilitychange',visibility)
    const timer=window.setInterval(check,400)
    return () => {
      clearInterval(timer); window.removeEventListener('vina:auth-changed',authChanged)
      window.removeEventListener('storage',storage); window.removeEventListener('pagehide',held)
      window.removeEventListener('hashchange',routeChanged); window.removeEventListener('popstate',routeChanged)
      document.removeEventListener('visibilitychange',visibility)
    }
  },[])

  useEffect(() => {
    invalidateList(renderRef.current.dirty?'dirty':'loading')
    const scope=liveScope()
    if (renderRef.current.dirty) return
    if (!scope) { setListState('held'); return }
    const controller=new AbortController()
    const ticket={epoch:listRef.current.epoch,scope,key,controller,data:null}
    listRef.current={epoch:ticket.epoch,ticket,controller}
    api.testDriveRead({
      status: status === '' ? undefined : Number(status),
      modelId: modelId === '' ? undefined : Number(modelId),
      q:appliedQ, page, pageSize
    },controller.signal).then(r=>{
      if (!listCurrent(ticket)) return
      const data=exactExistingPage(r.data,page,pageSize,status,modelId)
      if (!data) { invalidateList('error'); return }
      ticket.data=data; setListState('ready')
    }).catch(()=>{ if (listCurrent(ticket)) invalidateList('error') })
    return () => controller.abort()
  }, [status,modelId,appliedQ,page,pageSize,orgVersion,routeKey,refresh])

  useEffect(() => {
    invalidateLookups('loading')
    const scope=liveScope()
    if (!scope) { setLookupState('held'); return }
    const controller=new AbortController()
    const ticket={epoch:lookupRef.current.epoch,scope,key:'options',data:null}
    lookupRef.current={epoch:ticket.epoch,ticket,controller}
    Promise.all([api.testDriveModelsRead(controller.signal),api.testDriveLeadsRead(controller.signal)]).then(([m,l])=>{
      if (!lookupCurrent(ticket)) return
      const models=exactLookup(m.data),leads=exactLookup(Array.isArray(l.data)?l.data:l.data?.items)
      if (!models||!leads) { invalidateLookups('error'); return }
      ticket.data={models,leads}; setLookupState('ready')
    }).catch(()=>{ if (lookupCurrent(ticket)) invalidateLookups('error') })
    return () => controller.abort()
  }, [orgVersion,routeKey,lookupRefresh])

  function search(targetPage=1) {
    invalidateList('loading'); setAppliedQ(q); setPage(targetPage); setRefresh(v=>v+1)
    if (!activeLookups) setLookupRefresh(v=>v+1)
  }
  function changeFilter(set,value) {
    invalidateList('loading'); setAppliedQ(q); setPage(1); set(value); setRefresh(v=>v+1)
  }
  function changePage(targetPage,size=pageSize) {
    if (!listCurrent(listRef.current.ticket)) return
    invalidateList('loading'); setPage(targetPage); setPageSize(size); setRefresh(v=>v+1)
  }
  function openModal(initial) {
    const options=lookupRef.current.ticket, list=listRef.current.ticket
    if (!lookupCurrent(options)||!options.data || (initial.id&&(!listCurrent(list)||!currentRow(list.data,initial)))) return
    const ticket={options,list:initial.id?list:null,initial}; modalRef.current=ticket; setModalTd(initial)
  }
  function canSaveModal(ticket) {
    return !!ticket && modalRef.current===ticket && lookupCurrent(ticket.options) && !!ticket.options.data &&
      (!ticket.initial.id || (listCurrent(ticket.list)&&currentRow(ticket.list.data,ticket.initial)))
  }
  function openDelete(row) {
    const list=listRef.current.ticket
    if (!listCurrent(list)||!currentRow(list.data,row)) return
    deleteRef.current={list,row}; setDeleteTarget(row)
  }
  const modalTicket = modalRef.current
  const counts = recordedPageCounts(rows)

  useVinaPageExport(() => {
    const ticket=listRef.current.ticket
    if (!listCurrent(ticket)||!ticket.data||rows!==ticket.data.items) return null
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh sách Lịch Lái thử Toàn Showroom',
      subtitle: `Trang ${shownPage}/${totalPages} · Tổng ${total} lịch hẹn`,
      columns: ['Mã KH', 'Khách hàng', 'SĐT', 'Mẫu xe', 'Thời gian hẹn', 'GPLX', 'NV Phụ trách', 'Trạng thái'],
      rows: rows.map(t => [t.leadCode, t.leadName, t.leadPhone, t.modelName, fmtDateTime(t.scheduledAt), t.driverLicenseNo || '—', t.salesPerson || '—', t.statusText])
    }
    return {
      title: payload.title,
      onExportExcel: () => listCurrent(ticket)&&rows===ticket.data.items ? api.exportTableExcel({ ...payload, fileName: `MiniShowroom-LichLaiThu-${today}.xlsx` }) : undefined,
      onExportPdf: () => listCurrent(ticket)&&rows===ticket.data.items ? api.exportTablePdf({ ...payload, fileName: `MiniShowroom-LichLaiThu-${today}.pdf` }) : undefined
    }
  }, [rows, shownPage, totalPages, total])


  const setTdStatus = async (id, st, row) => {
    const ticket=listRef.current.ticket
    if (!listCurrent(ticket)||id!==row?.id||!currentRow(ticket.data,row)) return
    try {
      await api.setTdStatus(id, st)
      if (!listCurrent(ticket)) return
      notify(true, 'Đã cập nhật trạng thái lịch lái thử.')
      search(shownPage)
    } catch (e) { if (listCurrent(ticket)) notify(false, e.message) }
  }

  const handleDelete = async () => {
    const target=deleteRef.current
    if (!deleteTarget || !target || target.row!==deleteTarget || !listCurrent(target.list) || !currentRow(target.list.data,deleteTarget)) return
    try {
      await api.deleteTestDrive(deleteTarget.id)
      if (!listCurrent(target.list) || deleteRef.current!==target) return
      notify(true, 'Đã xóa lịch lái thử.')
      closeDelete(); search(shownPage)
    } catch (e) {
      if (listCurrent(target.list)&&deleteRef.current===target) { notify(false, e.message); closeDelete() }
    }
  }

  return (
    <section className="tdw" aria-labelledby="tdw-title">
      <header className="tdw-head">
        <div><div className="tdw-kicker">SHOWROOM / LỊCH HẸN</div><h1 id="tdw-title">Lịch lái thử</h1>
          <p>Điều phối khách hẹn và theo dõi trạng thái đã ghi nhận.</p></div>
        <button className="btn tdw-create" data-suite-action="primary" disabled={!activeLookups} onClick={()=>openModal({})}>+ Đặt lịch lái thử</button>
      </header>
      <div className="tdw-filter">
        <label>Trạng thái<select value={status} onChange={e=>changeFilter(setStatus,e.target.value)}>
          <option value="">Tất cả trạng thái</option>{TD_STATUSES.map((s,i)=><option key={i} value={i}>{s}</option>)}</select></label>
        <label>Mẫu xe<select value={modelId} onChange={e=>changeFilter(setModelId,e.target.value)} disabled={!activeLookups}>
          <option value="">Tất cả mẫu xe</option>{models.map(m=><option key={m.id} value={m.id}>{m.name}</option>)}</select></label>
        <form onSubmit={e=>{e.preventDefault();search()}} className="tdw-search"><label>Tìm lịch hẹn
          <input placeholder="Khách / SĐT / xe…" value={q} onChange={e=>{invalidateList('dirty');setQ(e.target.value)}} /></label>
          <button className="btn ghost" data-suite-action="subtle" type="submit">Tìm</button></form>
      </div>
      <div className="tdw-status" aria-live="polite">
        <div className="tdw-status-copy">{activeList?<><strong>{total} lịch theo bộ lọc</strong><span>Trang {shownPage}/{totalPages} · {rows.length} lịch đang hiển thị</span></>:<><strong>{listState==='loading'?'Đang tải lịch…':listState==='dirty'?'Bộ lọc chưa áp dụng':listState==='held'?'Cần tải lại đúng phạm vi':'Chưa tải được lịch'}</strong><span>Chưa có kết quả hiện tại</span></>}</div>
        <div className="tdw-counts" aria-label="Trạng thái trên trang đang hiển thị">{TD_STATUSES.map((s,i)=><span key={i} className={'tdw-count tdw-count-'+i}><b>{activeList?counts[i]:'—'}</b> {s}</span>)}<span className="tdw-count"><b>{activeList?counts[4]:'—'}</b> Khác</span></div>
      </div>
      {(lookupState==='error'||lookupState==='held')&&<div className="tdw-notice" role="status">Chưa tải được danh mục khách và mẫu xe. Tìm lại trước khi mở lịch sửa hoặc đặt lịch.</div>}
      {!activeList?<div className="tdw-empty" role={listState==='error'?'alert':'status'}>
        {listState==='loading'?<ShowroomPending compact announce={false} label="Đang lấy lịch từ hệ thống…" />:listState==='dirty'?'Nhấn Tìm để xem đúng bộ lọc hiện tại.':listState==='held'?'Phạm vi đã thay đổi. Nhấn Tìm để tải lại.':'Không thể xác nhận danh sách hiện tại. Nhấn Tìm để thử lại.'}
        </div>:<div className="table-wrap tdw-table"><table aria-label="Lịch lái thử đã ghi nhận">
        <thead><tr><th>Khách hàng</th><th>Mẫu xe</th><th>Thời gian hẹn</th><th>GPLX / ODO</th><th>NV Phụ trách</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
        <tbody>
            {rows.map(t => (
              <tr key={t.id}>
                <td data-label="Khách hàng">
                  <Link to={`/leads/${t.leadId}`}><strong>{t.leadName}</strong></Link>
                  <div className="muted" style={{ fontSize: 11.5 }}>{t.leadCode} · {t.leadPhone}</div>
                </td>
                <td data-label="Mẫu xe">{t.modelName}</td>
                <td data-label="Thời gian hẹn">{fmtDateTime(t.scheduledAt)}</td>
                <td data-label="GPLX / ODO">
                  <div>{t.driverLicenseNo || '—'}</div>
                  {(t.odoStart != null || t.odoEnd != null) && (
                    <div className="muted" style={{ fontSize: 11.5 }}>ODO: {t.odoStart ?? '—'} → {t.odoEnd ?? '—'} km</div>
                  )}
                </td>
                <td data-label="NV Phụ trách">{t.salesPerson || '—'}</td>
                <td data-label="Trạng thái"><Badge text={t.statusText} css={t.statusCss} /></td>
                <td data-label="Thao tác" className="right">
                  <div className="actions">
                    {t.status === 0 && (
                      <>
                        <button className="btn teal xs" onClick={() => setTdStatus(t.id, 1, t)}>Hoàn thành</button>
                        <button className="btn warn xs" onClick={() => setTdStatus(t.id, 2, t)}>Không đến</button>
                        <button className="btn gray xs" onClick={() => setTdStatus(t.id, 3, t)}>Hủy</button>
                      </>
                    )}
                    <button className="btn gray xs" disabled={!activeLookups} onClick={() => openModal(t)}>Sửa</button>
                    <button className="btn danger xs" onClick={() => openDelete(t)}>Xóa</button>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={7} className="muted tdw-empty" style={{ padding: 20 }}>Chưa có lịch lái thử.</td></tr>}

        </tbody>
      </table></div>}
      {activeList&&<Pagination page={shownPage} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p=>changePage(p)} onPageSizeChange={sz=>changePage(1,sz)} />}
      {modalTd!==null && canSaveModal(modalTicket)&&<TestDriveFormModal initial={modalTd} models={models} leads={leads}
        canSave={()=>canSaveModal(modalTicket)} onClose={closeModal}
        onSaved={msg=>{if(!canSaveModal(modalTicket))return;closeModal();notify(true,msg);search(shownPage)}} />}
      {deleteTarget&&deleteRef.current&&listCurrent(deleteRef.current.list)&&currentRow(deleteRef.current.list.data,deleteTarget)&&<ConfirmModal
        title="Xác nhận xóa lịch lái thử" message={'Xóa lịch lái thử của "'+deleteTarget.leadName+'" với xe "'+deleteTarget.modelName+'"?'}
        onCancel={closeDelete} onConfirm={handleDelete} />}
    </section>
  )
}
