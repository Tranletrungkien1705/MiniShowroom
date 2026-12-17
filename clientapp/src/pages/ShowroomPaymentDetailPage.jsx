import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash, InlineShowroomMediaBlock, buildShowroomSvgDataUrl, loadShowroomMediaBundle, saveShowroomMediaBundle } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const RECEIPT_TYPE_LABEL = {
  Deposit: 'Đặt cọc giữ xe (Deposit)',
  Counterpart: 'Tiền đối ứng (Counterpart)',
  BankDisbursement: 'Giải ngân Ngân hàng (BankDisbursement)',
  TradeInOffset: 'Bù trừ Thu cũ Đổi mới (TradeInOffset)',
  Refund: 'Hoàn tiền (Refund)',
  Forfeit: 'Khấu trừ hủy cọc (Forfeit)'
}

async function fetchAllPayments() {
  const first = await api.payments({ page: 1, pageSize: 100 })
  const items = [...(first.data?.items || [])]
  const totalPages = first.data?.totalPages || 1
  for (let p = 2; p <= totalPages; p++) {
    const next = await api.payments({ page: p, pageSize: 100 })
    items.push(...(next.data?.items || []))
  }
  return items
}

function readThreeDigits(num) {
  const digits = ['không', 'một', 'hai', 'ba', 'bốn', 'năm', 'sáu', 'bảy', 'tám', 'chín']
  const h = Math.floor(num / 100)
  const t = Math.floor((num % 100) / 10)
  const u = num % 10
  let s = ''
  if (h > 0) s += `${digits[h]} trăm `
  if (t > 1) {
    s += `${digits[t]} mươi `
    if (u === 1) s += 'mốt '
    else if (u === 5) s += 'lăm '
    else if (u > 0) s += `${digits[u]} `
  } else if (t === 1) {
    s += 'mười '
    if (u === 5) s += 'lăm '
    else if (u > 0) s += `${digits[u]} `
  } else if (t === 0 && u > 0) {
    if (h > 0) s += 'lẻ '
    s += `${digits[u]} `
  }
  return s.trim()
}

function moneyToVietnameseWords(amount) {
  const n = Math.round(Math.abs(Number(amount) || 0))
  if (n === 0) return 'Không đồng'
  const units = ['', 'nghìn', 'triệu', 'tỷ', 'nghìn tỷ']
  const parts = []
  let rem = n
  let idx = 0
  while (rem > 0 && idx < units.length) {
    const chunk = rem % 1000
    if (chunk > 0) {
      parts.unshift(`${readThreeDigits(chunk)} ${units[idx]}`.trim())
    }
    rem = Math.floor(rem / 1000)
    idx++
  }
  const sentence = parts.join(' ').replace(/\s+/g, ' ').trim()
  return sentence.charAt(0).toUpperCase() + sentence.slice(1) + ' đồng chẵn'
}

export default function ShowroomPaymentDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const navigate = useNavigate()

  const [tab, setTab] = useState('receipt')
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)

  const [payment, setPayment] = useState(null)
  const [allPayments, setAllPayments] = useState([])
  const [deal, setDeal] = useState(null)
  const [dealPayments, setDealPayments] = useState([])
  const [audits, setAudits] = useState([])
  const [approverName, setApproverName] = useState('Kế toán trưởng')
  const [mediaBundle, setMediaBundle] = useState(() => loadShowroomMediaBundle(`payment:${id}`))

  useEffect(() => {
    setMediaBundle(loadShowroomMediaBundle(`payment:${id}`))
  }, [id])

  const flash = useCallback((ok, text) => {
    setMsg({ ok, text })
    notify?.(ok, text)
  }, [notify])

  const loadAll = useCallback(async () => {
    setLoading(true)
    setErr('')
    try {
      const list = await fetchAllPayments()
      setAllPayments(list)
      const found = list.find(x => String(x.id) === String(id))
      if (!found) {
        setPayment(null)
        setErr(`Không tìm thấy phiếu thu #${id}.`)
        return
      }
      setPayment(found)

      const [dealRes, dpRes, auditRes] = await Promise.all([
        found.dealId ? api.deal(found.dealId).catch(() => ({ data: null })) : Promise.resolve({ data: null }),
        found.dealId ? api.dealPayments(found.dealId).catch(() => ({ data: [] })) : Promise.resolve({ data: [] }),
        api.auditLogs({ entityType: 'PaymentReceipt', q: found.receiptNo, page: 1, pageSize: 20 }).catch(() => ({ data: { items: [] } }))
      ])
      setDeal(dealRes.data || null)
      setDealPayments(Array.isArray(dpRes.data) ? dpRes.data : [])
      setAudits(auditRes.data?.items || [])
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoading(false)
    }
  }, [id])

  useEffect(() => {
    loadAll()
  }, [loadAll, orgVersion])

  const totalVerifiedOnDeal = useMemo(() => {
    return dealPayments
      .filter(p => p.verificationStatus === 'Verified' && p.receiptType !== 'Refund')
      .reduce((acc, p) => acc + (Number(p.amount) || 0), 0)
  }, [dealPayments])

  const buildExportPayload = useCallback(() => {
    if (!payment) return null
    return {
      title: `Biên lai Thu tiền Showroom — ${payment.receiptNo}`,
      subtitle: `Thương vụ: ${payment.dealCode} · Khách hàng: ${payment.customerName} · Trạng thái: ${payment.verificationStatus}`,
      columns: ['Hạng mục', 'Nội dung chi tiết'],
      rows: [
        ['Số Phiếu thu', payment.receiptNo],
        ['Mã Thương vụ (Deal)', payment.dealCode],
        ['Khách hàng nộp tiền', payment.customerName],
        ['Mẫu xe / Số VIN', deal ? `${deal.modelName} · ${deal.vin || 'Chưa gán VIN'}` : '—'],
        ['Loại phiếu thu', RECEIPT_TYPE_LABEL[payment.receiptType] || payment.receiptType],
        ['Phương thức thanh toán', payment.paymentMethod],
        ['Mã tham chiếu Ngân hàng (FT/Ref)', payment.bankRefNo || '—'],
        ['Số tiền thu', fmtMoney(payment.amount)],
        ['Bằng chữ', moneyToVietnameseWords(payment.amount)],
        ['Trạng thái đối soát', payment.verificationStatus],
        ['Kế toán đối soát', payment.verifiedBy || 'Chờ đối soát'],
        ['Thời điểm đối soát', fmtDateTime(payment.verifiedAt)],
        ['Thời gian lập phiếu', fmtDateTime(payment.createdAt)],
        ['Ghi chú', payment.note || '—']
      ]
    }
  }, [payment, deal])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = buildExportPayload()
    if (!payload) return { title: 'Chi tiết Phiếu thu & Biên lai Showroom' }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BienLai-${payment.receiptNo}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BienLai-${payment.receiptNo}-${today}.pdf` })
    }
  }, [payment, buildExportPayload])

  const handleVerify = async () => {
    if (!payment || payment.verificationStatus === 'Verified') return
    setSaving(true)
    try {
      await api.verifyPayment(payment.id, approverName.trim() || 'Kế toán trưởng')
      flash(true, `Đã đối soát tiền về cho phiếu thu ${payment.receiptNo} (${payment.dealCode}).`)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleExportReceipt = async (kind) => {
    const payload = buildExportPayload()
    if (!payload || !payment) return
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    try {
      if (kind === 'pdf') {
        await api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BienLai-${payment.receiptNo}-${today}.pdf` })
      } else {
        await api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BienLai-${payment.receiptNo}-${today}.xlsx` })
      }
      flash(true, `Đã xuất biên lai ${payment.receiptNo} (${kind.toUpperCase()}).`)
    } catch (ex) {
      flash(false, ex.message)
    }
  }

  if (loading && !payment) return <p className="muted">Đang tải chi tiết phiếu thu &amp; biên lai thanh toán…</p>
  if (err && !payment) {
    return (
      <div data-no-row-detail="true">
        <div className="toolbar">
          <Link to="/payments" className="btn gray sm">← Quay lại Sổ Phiếu thu</Link>
        </div>
        <Flash msg={{ ok: false, text: err }} />
      </div>
    )
  }
  if (!payment) return null

  const isVerified = payment.verificationStatus === 'Verified'
  const showVietQr = payment.paymentMethod === 'VietQR' || payment.paymentMethod === 'Chuyển khoản NH'

  return (
    <div data-no-row-detail="true">
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/payments" className="btn gray sm">← Sổ Phiếu thu &amp; VietQR</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/payments">Thu tiền &amp; Mã QR</Link> / <strong>{payment.receiptNo}</strong>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>{payment.receiptNo} — {payment.customerName}</h1>
                <Badge text={payment.receiptType} css={payment.receiptType === 'Refund' ? 'danger' : 'primary'} />
                <Badge text={payment.verificationStatus} css={isVerified ? 'success' : 'warning'} />
              </div>
            </div>
          </div>
          <div className="actions">
            {allPayments.length > 1 && (
              <select
                style={{ maxWidth: 225 }}
                aria-label="Chuyển phiếu thu"
                value={payment.id}
                onChange={e => navigate(`/payments/${e.target.value}`)}
              >
                {allPayments.map(p => (
                  <option key={p.id} value={p.id}>{p.receiptNo} — {p.customerName}</option>
                ))}
              </select>
            )}
            <button type="button" className="btn teal sm" onClick={() => handleExportReceipt('pdf')}>Xuất Biên lai (.pdf)</button>
            <button type="button" className="btn ghost sm" onClick={() => window.print()}>In Biên lai</button>
            {!isVerified && (
              <button type="button" className="btn sm" disabled={saving} onClick={handleVerify}>
                Xác nhận tiền về
              </button>
            )}
          </div>
        </div>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}
      {msg && <Flash msg={msg} />}

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: payment.receiptType === 'Refund' ? 'var(--danger)' : 'var(--brand)' }}>
            {fmtMoney(payment.amount)}
          </div>
          <div className="l">{RECEIPT_TYPE_LABEL[payment.receiptType] || payment.receiptType}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 17, color: isVerified ? 'var(--success)' : 'var(--warning)' }}>
            {isVerified ? 'Đã đối soát (Verified)' : 'Chờ đối soát (Pending)'}
          </div>
          <div className="l">{isVerified ? `Duyệt bởi ${payment.verifiedBy || 'Kế toán'}` : 'Chưa xác nhận tiền về sổ phụ'}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: 'var(--info)' }}>{fmtMoney(totalVerifiedOnDeal)}</div>
          <div className="l">Lũy kế đã thu xác nhận trên {payment.dealCode}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: (deal?.remaining ?? 0) > 0 ? 'var(--danger)' : 'var(--success)' }}>
            {deal ? fmtMoney(deal.remaining) : '—'}
          </div>
          <div className="l">Công nợ còn lại · Ref: {payment.bankRefNo || '—'}</div>
        </div>
      </div>

      {/* 3 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'receipt'} className={`fp-tab ${tab === 'receipt' ? 'active' : ''}`} onClick={() => setTab('receipt')}>
          1. Chi tiết Biên lai &amp; Thương vụ liên kết
        </button>
        <button type="button" role="tab" aria-selected={tab === 'reconcile'} className={`fp-tab ${tab === 'reconcile' ? 'active' : ''}`} onClick={() => setTab('reconcile')}>
          2. Đối soát Kế toán &amp; Xuất Chứng từ
        </button>
        <button type="button" role="tab" aria-selected={tab === 'history'} className={`fp-tab ${tab === 'history' ? 'active' : ''}`} onClick={() => setTab('history')}>
          3. Lịch sử Thu tiền Deal ({dealPayments.length}) &amp; Nhật ký
        </button>
      </div>

      {/* TAB 1: FULL RECEIPT & LINKED DEAL */}
      {tab === 'receipt' && (
        <div className="grid-2">
          <div className="card">
            <h2>Biên lai Thu tiền / Đặt cọc Showroom</h2>
            <dl className="dl" style={{ marginBottom: 14 }}>
              <dt>Số phiếu thu</dt><dd><strong>{payment.receiptNo}</strong></dd>
              <dt>Loại phiếu</dt><dd><Badge text={RECEIPT_TYPE_LABEL[payment.receiptType] || payment.receiptType} css={payment.receiptType === 'Refund' ? 'danger' : 'primary'} /></dd>
              <dt>Phương thức thanh toán</dt><dd><strong>{payment.paymentMethod}</strong></dd>
              <dt>Mã tham chiếu NH (FT)</dt><dd>{payment.bankRefNo ? <span className="pill">{payment.bankRefNo}</span> : '—'}</dd>
              <dt>Số tiền nộp</dt><dd><strong style={{ fontSize: 15, color: 'var(--brand)' }}>{fmtMoney(payment.amount)}</strong></dd>
              <dt>Số tiền bằng chữ</dt><dd><em>{moneyToVietnameseWords(payment.amount)}</em></dd>
              <dt>Thời gian lập phiếu</dt><dd>{fmtDateTime(payment.createdAt)}</dd>
              <dt>Trạng thái đối soát</dt><dd><Badge text={payment.verificationStatus} css={isVerified ? 'success' : 'warning'} /></dd>
              <dt>Kế toán xác nhận</dt><dd>{payment.verifiedBy || 'Chờ kế toán đối soát'}</dd>
              <dt>Thời điểm xác nhận</dt><dd>{fmtDateTime(payment.verifiedAt)}</dd>
              <dt>Nội dung / Ghi chú</dt><dd>{payment.note || '—'}</dd>
            </dl>

            {showVietQr && (
              <div style={{ background: '#f0f9ff', border: '1px solid #bae6fd', borderRadius: 10, padding: 12, display: 'flex', gap: 12, alignItems: 'center', flexWrap: 'wrap' }}>
                <img
                  src={buildShowroomSvgDataUrl({ title: `VietQR ${payment.receiptNo}`, code: payment.dealCode, subtitle: fmtMoney(payment.amount), kind: 'payment' })}
                  alt={`VietQR ${payment.receiptNo}`}
                  style={{ width: 92, height: 62, objectFit: 'cover', borderRadius: 8, border: '1px solid #bae6fd', background: '#fff' }}
                />
                <div style={{ fontSize: 12.5, minWidth: 0, flex: 1 }}>
                  <div style={{ fontWeight: 700, color: '#0369a1' }}>Thông tin Chuyển khoản / VietQR Showroom 3S</div>
                  <div>Ngân hàng: <strong>Techcombank</strong> · STK: <strong>1903888999002</strong></div>
                  <div>Số tiền: <strong>{fmtMoney(payment.amount)}</strong></div>
                  <div>Nội dung CK: <strong>{payment.receiptNo} {payment.dealCode}</strong></div>
                </div>
              </div>
            )}
            <InlineShowroomMediaBlock
              title={payment.receiptNo}
              heading="Ảnh UNC Ngân hàng / Video giao dịch / Biên lai PDF"
              fallbackMeta={{ title: payment.receiptNo, code: payment.dealCode, subtitle: fmtMoney(payment.amount), kind: 'payment' }}
              bundle={mediaBundle}
              onChange={(next) => {
                setMediaBundle(next)
                saveShowroomMediaBundle(`payment:${id}`, next)
              }}
            />
          </div>

          <div className="card">
            <h2>Thương vụ &amp; Khách hàng Liên kết</h2>
            {deal ? (
              <>
                <dl className="dl" style={{ marginBottom: 14 }}>
                  <dt>Mã Thương vụ</dt>
                  <dd><Link to={`/deals/${deal.id}`}><strong>{deal.code}</strong></Link> <Badge text={deal.statusText} css={deal.statusCss} /></dd>
                  <dt>Khách hàng</dt><dd><strong>{deal.buyerName || deal.leadName}</strong></dd>
                  <dt>SĐT / CCCD</dt><dd>{deal.buyerPhone || '—'} · {deal.buyerIdNo || '—'}</dd>
                  <dt>Địa chỉ</dt><dd>{deal.buyerAddress || '—'}</dd>
                  <dt>Mẫu xe / Màu</dt><dd><strong>{deal.modelName}</strong> ({deal.color || '—'})</dd>
                  <dt>Số VIN / Biển số</dt><dd>{deal.vin || 'Chưa gán VIN'} · {deal.licensePlate || 'Chờ biển số'}</dd>
                  <dt>Tổng giá lăn bánh</dt><dd><strong>{fmtMoney(deal.totalPayable)}</strong></dd>
                  <dt>Đã ghi nhận cọc</dt><dd>{fmtMoney(deal.depositAmount)}</dd>
                  <dt>Khoản vay Ngân hàng</dt><dd>{deal.loanAmount > 0 ? `${fmtMoney(deal.loanAmount)} (${deal.bankName || 'NH'})` : 'Thanh toán trực tiếp'}</dd>
                  <dt>Còn phải thu</dt><dd><strong style={{ color: deal.remaining > 0 ? 'var(--danger)' : 'var(--success)' }}>{fmtMoney(deal.remaining)}</strong></dd>
                  <dt>TVBH phụ trách</dt><dd>{deal.salesPerson || '—'}</dd>
                </dl>
                <div className="actions" style={{ justifyContent: 'flex-start' }}>
                  <Link className="btn ghost sm" to={`/deals/${deal.id}`}>Mở Hồ sơ Deal →</Link>
                  <Link className="btn ghost sm" to={`/plate-registration/${deal.id}`}>Đăng ký Biển số</Link>
                  <Link className="btn ghost sm" to={`/handover/${deal.id}`}>PDI &amp; Giao xe</Link>
                </div>
              </>
            ) : (
              <p className="muted">Không tải được thông tin chi tiết thương vụ {payment.dealCode}.</p>
            )}
          </div>
        </div>
      )}

      {/* TAB 2: RECONCILIATION & EXPORT */}
      {tab === 'reconcile' && (
        <div className="grid-2">
          <div className="card">
            <h2>Đối soát Sổ phụ Ngân hàng &amp; Xác nhận Tiền về</h2>
            {isVerified ? (
              <div className="flash ok">
                Phiếu thu <strong>{payment.receiptNo}</strong> đã được đối soát tiền về thành công bởi <strong>{payment.verifiedBy || 'Kế toán trưởng'}</strong> lúc {fmtDateTime(payment.verifiedAt)}.
              </div>
            ) : (
              <div className="fp-box">
                <div className="muted" style={{ fontSize: 12.5, marginBottom: 10 }}>
                  {payment.receiptType === 'Deposit'
                    ? 'Khi xác nhận tiền về, hệ thống tự động cộng vào Tiền cọc của Deal, chuyển trạng thái sang Đã cọc và mở khóa cổng DepositCleared trên PDI.'
                    : payment.receiptType === 'BankDisbursement'
                      ? 'Khi xác nhận tiền về, hệ thống tự động đánh dấu BankApproved và mở khóa cổng BankDisbursementCleared trên PDI.'
                      : 'Xác nhận khớp sổ phụ ngân hàng và ghi nhận bút toán thu tiền cho thương vụ.'}
                </div>
                <Field label="Kế toán xác nhận đối soát">
                  <input value={approverName} onChange={e => setApproverName(e.target.value)} placeholder="VD: Kế toán trưởng" />
                </Field>
                <div className="actions" style={{ justifyContent: 'flex-start', marginTop: 12 }}>
                  <button type="button" className="btn sm" disabled={saving} onClick={handleVerify}>
                    Xác nhận Tiền về &amp; Hoàn tất Đối soát
                  </button>
                </div>
              </div>
            )}
          </div>

          <div className="card">
            <h2>In ấn &amp; Xuất Chứng từ Biên lai</h2>
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="muted" style={{ fontSize: 12.5, marginBottom: 12 }}>
                Xuất biên lai thu tiền cho khách hàng ký xác nhận hoặc lưu hồ sơ kế toán Showroom 3S.
              </div>
              <div className="actions" style={{ justifyContent: 'flex-start' }}>
                <button type="button" className="btn teal sm" onClick={() => handleExportReceipt('pdf')}>
                  Tải Biên lai PDF (.pdf)
                </button>
                <button type="button" className="btn ghost sm" onClick={() => handleExportReceipt('xlsx')}>
                  Xuất Excel (.xlsx)
                </button>
                <button type="button" className="btn gray sm" onClick={() => window.print()}>
                  In trực tiếp (Print)
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* TAB 3: DEAL PAYMENT HISTORY & AUDIT */}
      {tab === 'history' && (
        <div className="grid-2">
          <div className="card">
            <h2>Tất cả Phiếu thu của Thương vụ {payment.dealCode} ({dealPayments.length})</h2>
            <div className="table-wrap" style={{ marginBottom: 0 }}>
              <table>
                <thead>
                  <tr>
                    <th>Số phiếu</th>
                    <th>Loại</th>
                    <th>Phương thức</th>
                    <th className="right">Số tiền</th>
                    <th>Đối soát</th>
                  </tr>
                </thead>
                <tbody>
                  {dealPayments.map(p => (
                    <tr
                      key={p.id}
                      style={{ cursor: 'pointer', background: p.id === payment.id ? '#ecfdf5' : undefined }}
                      onClick={() => navigate(`/payments/${p.id}`)}
                    >
                      <td>
                        <Link to={`/payments/${p.id}`} onClick={e => e.stopPropagation()}>
                          <strong>{p.receiptNo}</strong>
                        </Link>
                        {p.id === payment.id && <span className="pill" style={{ marginLeft: 6 }}>Đang xem</span>}
                      </td>
                      <td><Badge text={p.receiptType} css={p.receiptType === 'Refund' ? 'danger' : 'primary'} /></td>
                      <td>{p.paymentMethod}</td>
                      <td className="right"><strong>{fmtMoney(p.amount)}</strong></td>
                      <td><Badge text={p.verificationStatus} css={p.verificationStatus === 'Verified' ? 'success' : 'warning'} /></td>
                    </tr>
                  ))}
                  {dealPayments.length === 0 && (
                    <tr><td colSpan={5} className="muted">Chưa có phiếu thu nào.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h2>Nhật ký Kiểm toán Phiếu thu ({audits.length})</h2>
            <div className="table-wrap" style={{ marginBottom: 0 }}>
              <table>
                <thead>
                  <tr>
                    <th>Thời gian</th>
                    <th>Hành động</th>
                    <th>Người thực hiện</th>
                    <th>Chi tiết</th>
                  </tr>
                </thead>
                <tbody>
                  {audits.map(a => (
                    <tr key={a.id}>
                      <td style={{ whiteSpace: 'nowrap' }}>{fmtDateTime(a.createdAt)}</td>
                      <td><span className="pill">{a.action}</span></td>
                      <td>{a.actor}</td>
                      <td>{a.detail}</td>
                    </tr>
                  ))}
                  {audits.length === 0 && (
                    <tr><td colSpan={4} className="muted">Chưa ghi nhận nhật ký biến động.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
