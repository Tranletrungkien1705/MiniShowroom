import React, { useRef } from 'react'

export function Badge({ text, css }) {
  return <span className={`badge ${css || 'secondary'}`}>{text}</span>
}

export function Flash({ msg }) {
  return msg ? <div className={`flash ${msg.ok ? 'ok' : 'err'}`}>{msg.text}</div> : null
}

export function Toast({ toast }) {
  if (!toast) return null
  return <div className={`toast ${toast.ok ? 'ok' : 'err'}`}>{toast.text}</div>
}

export function Modal({ title, onClose, wide = false, children }) {
  const backdropDown = useRef(false)
  return (
    <div
      className="modal-bg"
      role="dialog"
      aria-modal="true"
      onMouseDown={e => { backdropDown.current = e.target === e.currentTarget }}
      onClick={e => {
        if (backdropDown.current && e.target === e.currentTarget) onClose?.()
        backdropDown.current = false
      }}
    >
      <div className={`modal ${wide ? 'wide' : ''}`} onClick={e => e.stopPropagation()}>
        <div className="row" style={{ marginBottom: 12 }}>
          <h2 style={{ flex: 1, margin: 0 }}>{title}</h2>
          <button type="button" className="btn gray sm" style={{ flex: 'none' }} onClick={onClose}>Đóng</button>
        </div>
        {children}
      </div>
    </div>
  )
}

export function ConfirmModal({ title, message, confirmText = 'Xác nhận xóa', danger = true, onCancel, onConfirm }) {
  return (
    <Modal title={title} onClose={onCancel}>
      <p style={{ margin: '0 0 16px' }}>{message}</p>
      <div className="actions">
        <button className="btn gray sm" onClick={onCancel}>Hủy bỏ</button>
        <button className={`btn sm ${danger ? 'danger' : ''}`} onClick={onConfirm}>{confirmText}</button>
      </div>
    </Modal>
  )
}

export function Field({ label, children }) {
  return <div style={{ flex: 1, minWidth: 0 }}><label>{label}</label>{children}</div>
}

export function Pagination({ page, pageSize, total, totalPages, onPageChange, onPageSizeChange }) {
  const safeTotal = total ?? 0
  const safePages = Math.max(1, totalPages || 1)
  const safePage = Math.min(Math.max(1, page || 1), safePages)

  return (
    <div className="pager">
      <div className="pager-info">
        Trang {safePage} / {safePages} · Tổng {safeTotal} bản ghi
      </div>
      <div className="pager-controls">
        <span className="muted" style={{ fontSize: 12.5 }}>Hiển thị:</span>
        <select
          aria-label="Số dòng mỗi trang"
          value={pageSize}
          onChange={e => onPageSizeChange(Number(e.target.value))}
        >
          <option value={15}>15 / trang</option>
          <option value={25}>25 / trang</option>
          <option value={50}>50 / trang</option>
        </select>
        <button className="btn gray sm" disabled={safePage <= 1} onClick={() => onPageChange(1)}>«</button>
        <button className="btn gray sm" disabled={safePage <= 1} onClick={() => onPageChange(safePage - 1)}>Trước</button>
        <button className="btn gray sm" disabled={safePage >= safePages} onClick={() => onPageChange(safePage + 1)}>Sau</button>
        <button className="btn gray sm" disabled={safePage >= safePages} onClick={() => onPageChange(safePages)}>»</button>
      </div>
    </div>
  )
}
