import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const LOAN_CSS = {
  CollectingDocs: 'secondary',
  Submitted: 'info',
  Appraised: 'primary',
  GuaranteeIssued: 'warning',
  MortgageRegistered: 'info',
  Disbursed: 'success',
  Rejected: 'danger'
}

const LOAN_STEPS = [
  { key: 'CollectingDocs', label: '1. Thu thập hồ sơ' },
  { key: 'Submitted', label: '2. Đã nộp NH' },
  { key: 'Appraised', label: '3. Thẩm định' },
  { key: 'GuaranteeIssued', label: '4. Cấp Bảo lãnh' },
  { key: 'MortgageRegistered', label: '5. Đăng ký Thế chấp' },
  { key: 'Disbursed', label: '6. Đã Giải ngân' }
]

async function fetchAllLoans() {
  const first = await api.loans({ page: 1, pageSize: 100 })
  const items = [...(first.data?.items || [])]
  const totalPages = first.data?.totalPages || 1
  for (let p = 2; p <= totalPages; p++) {
    const next = await api.loans({ page: p, pageSize: 100 })
    items.push(...(next.data?.items || []))
  }
  return items
}

function buildSchedule(principal, termMonths, annualRatePct, mode) {
  const P = Math.max(0, Number(principal) || 0)
  const n = Math.max(1, Math.min(180, Number(termMonths) || 60))
  const r = Math.max(0, Number(annualRatePct) || 0) / 100 / 12
  if (P <= 0) {
    return { rows: [], firstMonth: 0, lastMonth: 0, totalInterest: 0, totalPaid: 0 }
  }

  const rows = []
  let balance = P
  let totalInterest = 0
  const fixedPrincipal = P / n
  const annuityPayment = r > 0 ? (P * r * Math.pow(1 + r, n)) / (Math.pow(1 + r, n) - 1) : fixedPrincipal

  for (let m = 1; m <= n; m++) {
    const openBal = balance
    const interest = openBal * r
    let principalPay = mode === 'annuity' ? Math.max(0, annuityPayment - interest) : fixedPrincipal
    if (m === n || principalPay > openBal) principalPay = openBal
    const payment = principalPay + interest
    const closeBal = Math.max(0, openBal - principalPay)
    totalInterest += interest
    rows.push({
      month: m,
      openBal: Math.round(openBal),
      principal: Math.round(principalPay),
      interest: Math.round(interest),
      payment: Math.round(payment),
      closeBal: Math.round(closeBal)
    })
    balance = closeBal
  }

  return {
    rows,
    firstMonth: rows[0]?.payment || 0,
    lastMonth: rows[rows.length - 1]?.payment || 0,
    totalInterest: Math.round(totalInterest),
    totalPaid: Math.round(P + totalInterest)
  }
}

export default function LoanDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const navigate = useNavigate()

  const [tab, setTab] = useState('overview')
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)

  const [loan, setLoan] = useState(null)
  const [allLoans, setAllLoans] = useState([])
  const [deal, setDeal] = useState(null)
  const [bank, setBank] = useState(null)
  const [dealPayments, setDealPayments] = useState([])
  const [audits, setAudits] = useState([])

  // Schedule preview state
  const [schedMode, setSchedMode] = useState('declining')
  const [showAllMonths, setShowAllMonths] = useState(false)

  // Bank workflow inline state
  const [guaranteeNo, setGuaranteeNo] = useState('')
  const [actionNote, setActionNote] = useState('')
  const [showReject, setShowReject] = useState(false)
  const [rejectReason, setRejectReason] = useState('')

  const flash = useCallback((ok, text) => {
    setMsg({ ok, text })
    notify?.(ok, text)
  }, [notify])

  const loadAll = useCallback(async () => {
    setLoading(true)
    setErr('')
    try {
      const [loansList, banksRes] = await Promise.all([
        fetchAllLoans(),
        api.mastersList('banks', { page: 1, pageSize: 50 }).catch(() => ({ data: { items: [] } }))
      ])
      setAllLoans(loansList)
      const found = loansList.find(x => String(x.id) === String(id))
      if (!found) {
        setLoan(null)
        setErr(`Không tìm thấy hồ sơ vay #${id}.`)
        return
      }
      setLoan(found)
      setGuaranteeNo(found.guaranteeNo || `BL-${found.bankCode}-${found.dealCode}`)
      setActionNote(found.note || '')

      const banks = banksRes.data?.items || []
      setBank(banks.find(b => b.bankCode === found.bankCode) || null)

      const [dealRes, payRes, auditRes] = await Promise.all([
        found.dealId ? api.deal(found.dealId).catch(() => ({ data: null })) : Promise.resolve({ data: null }),
        found.dealId ? api.dealPayments(found.dealId).catch(() => ({ data: [] })) : Promise.resolve({ data: [] }),
        api.auditLogs({ entityType: 'LoanApplication', q: found.loanNo, page: 1, pageSize: 20 }).catch(() => ({ data: { items: [] } }))
      ])
      setDeal(dealRes.data || null)
      setDealPayments(Array.isArray(payRes.data) ? payRes.data : [])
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

  const schedule = useMemo(() => {
    if (!loan) return { rows: [], firstMonth: 0, lastMonth: 0, totalInterest: 0, totalPaid: 0 }
    return buildSchedule(loan.loanAmount, loan.termMonths, loan.interestRatePct, schedMode)
  }, [loan, schedMode])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!loan) return { title: 'Chi tiết Hồ sơ Vay Ngân hàng' }
    const payload = {
      title: `Hồ sơ Vay Ngân hàng ${loan.loanNo} — ${loan.customerName}`,
      subtitle: `Deal: ${loan.dealCode} · NH: ${loan.bankName} · Vay: ${fmtMoney(loan.loanAmount)} · LTV ${loan.ltvPct}% · ${loan.termMonths}T · ${loan.interestRatePct}%/năm`,
      columns: ['Kỳ', 'Dư nợ đầu kỳ', 'Trả gốc', 'Trả lãi', 'Tổng trả hàng tháng', 'Dư nợ cuối kỳ'],
      rows: schedule.rows.map(r => [`Tháng ${r.month}`, r.openBal, r.principal, r.interest, r.payment, r.closeBal])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-HoSoVay-${loan.loanNo}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-HoSoVay-${loan.loanNo}-${today}.pdf` })
    }
  }, [loan, schedule])

  const runTransition = async (nextStatus) => {
    if (!loan) return
    if (nextStatus === 'Rejected' && !rejectReason.trim()) {
      flash(false, 'Vui lòng nhập lý do ngân hàng từ chối.')
      return
    }
    setSaving(true)
    try {
      await api.transitionLoan(loan.id, {
        status: nextStatus,
        guaranteeNo: nextStatus === 'Rejected' ? '' : guaranteeNo.trim(),
        rejectReason: nextStatus === 'Rejected' ? rejectReason.trim() : '',
        note: actionNote.trim()
      })
      flash(true, `Đã cập nhật hồ sơ vay ${loan.loanNo} → ${nextStatus}`)
      setShowReject(false)
      setRejectReason('')
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  if (loading && !loan) return <p className="muted">Đang tải chi tiết hồ sơ vay ngân hàng…</p>
  if (err && !loan) {
    return (
      <div data-no-row-detail="true">
        <div className="toolbar">
          <Link to="/loans" className="btn gray sm">← Quay lại Danh sách Hồ sơ Vay</Link>
        </div>
        <Flash msg={{ ok: false, text: err }} />
      </div>
    )
  }
  if (!loan) return null

  const currentStepIdx = LOAN_STEPS.findIndex(s => s.key === loan.status)
  const visibleSchedule = showAllMonths ? schedule.rows : schedule.rows.slice(0, 12)
  const isClosed = loan.status === 'Disbursed' || loan.status === 'Rejected'

  return (
    <div data-no-row-detail="true">
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/loans" className="btn gray sm">← Danh sách Hồ sơ Vay</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/loans">Hồ sơ vay ngân hàng</Link> / <strong>{loan.loanNo}</strong>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>{loan.loanNo} — {loan.customerName}</h1>
                <Badge text={loan.status} css={LOAN_CSS[loan.status] || 'secondary'} />
                <span className="pill">{loan.bankName}</span>
              </div>
            </div>
          </div>
          <div className="actions">
            {allLoans.length > 1 && (
              <select
                style={{ maxWidth: 225 }}
                aria-label="Chuyển hồ sơ vay"
                value={loan.id}
                onChange={e => navigate(`/loans/${e.target.value}`)}
              >
                {allLoans.map(l => (
                  <option key={l.id} value={l.id}>{l.loanNo} — {l.customerName}</option>
                ))}
              </select>
            )}
            <Link className="btn ghost sm" to={`/deals/${loan.dealId}`}>Mở Deal {loan.dealCode} →</Link>
            <Link className="btn ghost sm" to={`/handover/${loan.dealId}`}>PDI Giao xe</Link>
          </div>
        </div>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}
      {msg && <Flash msg={msg} />}

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--brand)', fontSize: 19 }}>{fmtMoney(loan.loanAmount)}</div>
          <div className="l">Số tiền vay · LTV {loan.ltvPct}% (Trần NH {bank?.maxLtvPct ?? 85}%)</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19 }}>{loan.termMonths} tháng · {loan.interestRatePct}%</div>
          <div className="l">Góp tháng đầu dự kiến: {fmtMoney(schedule.firstMonth)}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: 'var(--info)' }}>{fmtMoney(schedule.totalInterest)}</div>
          <div className="l">Tổng lãi dự kiến (Gốc+Lãi: {fmtMoney(schedule.totalPaid)})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 16, color: loan.guaranteeNo ? 'var(--success)' : 'var(--warning)' }}>
            {loan.guaranteeNo || 'Chưa cấp Bảo lãnh'}
          </div>
          <div className="l">{loan.disbursedAt ? `Giải ngân: ${fmtDateTime(loan.disbursedAt)}` : 'Chưa giải ngân'}</div>
        </div>
      </div>

      {/* Bank Approval Stepper */}
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8, marginBottom: 6 }}>
          <h3 style={{ margin: 0 }}>Tiến trình Phê duyệt Tín dụng Ngân hàng</h3>
          <span className="muted" style={{ fontSize: 12 }}>
            SLA dự kiến: {bank?.slaApprovalHours ?? 24} giờ · Nộp lúc {fmtDateTime(loan.createdAt)}
          </span>
        </div>
        <div className="stage-stepper">
          {LOAN_STEPS.map((st, idx) => {
            const cls = loan.status === 'Rejected'
              ? (idx === 0 ? 'done' : '')
              : idx < currentStepIdx ? 'done' : idx === currentStepIdx ? 'active' : ''
            return (
              <div key={st.key} className={`stage-step ${cls}`.trim()}>
                {st.label}
              </div>
            )
          })}
          {loan.status === 'Rejected' && (
            <div className="stage-step lost">Đã từ chối tín dụng</div>
          )}
        </div>
        {loan.rejectReason && (
          <div className="fp-danger-box" style={{ marginTop: 10 }}>
            <strong>Lý do ngân hàng từ chối:</strong> {loan.rejectReason}
          </div>
        )}
      </div>

      {/* 3 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'overview'} className={`fp-tab ${tab === 'overview' ? 'active' : ''}`} onClick={() => setTab('overview')}>
          1. Hồ sơ Vay, Khách hàng &amp; Xe
        </button>
        <button type="button" role="tab" aria-selected={tab === 'schedule'} className={`fp-tab ${tab === 'schedule' ? 'active' : ''}`} onClick={() => setTab('schedule')}>
          2. Lịch Trả góp Dự kiến ({loan.termMonths} kỳ)
        </button>
        <button type="button" role="tab" aria-selected={tab === 'workflow'} className={`fp-tab ${tab === 'workflow' ? 'active' : ''}`} onClick={() => setTab('workflow')}>
          3. Phê duyệt Ngân hàng &amp; Giải ngân ({dealPayments.length} phiếu thu)
        </button>
      </div>

      {/* TAB 1: OVERVIEW */}
      {tab === 'overview' && (
        <div className="grid-2">
          <div className="card">
            <h2>Thông tin Khách hàng &amp; Xe tài sản bảo đảm</h2>
            <dl className="dl">
              <dt>Khách hàng vay</dt><dd><strong>{deal?.buyerName || loan.customerName}</strong></dd>
              <dt>Số điện thoại</dt><dd>{deal?.buyerPhone || '—'}</dd>
              <dt>CCCD / CMND</dt><dd>{deal?.buyerIdNo || '—'}</dd>
              <dt>Địa chỉ hộ khẩu</dt><dd>{deal?.buyerAddress || '—'}</dd>
              <dt>Thương vụ liên kết</dt>
              <dd><Link to={`/deals/${loan.dealId}`}><strong>{loan.dealCode}</strong></Link> {deal && <Badge text={deal.statusText} css={deal.statusCss} />}</dd>
              <dt>Mẫu xe thế chấp</dt><dd><strong>{deal?.modelName || '—'}</strong> {deal?.color ? `(${deal.color})` : ''}</dd>
              <dt>Số khung VIN</dt><dd>{deal?.vin || 'Chưa gán VIN'}</dd>
              <dt>Biển số TT79</dt><dd>{deal?.licensePlate || 'Chờ bấm biển'}</dd>
              <dt>Giá xe / Lăn bánh</dt>
              <dd>{deal ? `${fmtMoney(deal.finalPrice)} / Tổng ${fmtMoney(deal.totalPayable)}` : '—'}</dd>
              <dt>Tiền đối ứng / Cọc</dt>
              <dd>{deal ? `${fmtMoney(deal.depositAmount)} · Còn lại ${fmtMoney(deal.remaining)}` : '—'}</dd>
              <dt>TVBH phụ trách</dt><dd>{deal?.salesPerson || '—'}</dd>
            </dl>
          </div>

          <div className="card">
            <h2>Chi tiết Khoản vay &amp; Ngân hàng Đối tác</h2>
            <dl className="dl">
              <dt>Mã hồ sơ tín dụng</dt><dd><strong>{loan.loanNo}</strong></dd>
              <dt>Ngân hàng</dt><dd><strong>{loan.bankName}</strong> ({loan.bankCode})</dd>
              <dt>Chuyên viên QHKH (RM)</dt><dd>{bank?.rmContactName || 'Chuyên viên Auto Loan'} {bank?.rmPhone ? `· ${bank.rmPhone}` : ''}</dd>
              <dt>Số tiền đề nghị vay</dt><dd><strong style={{ color: 'var(--brand)' }}>{fmtMoney(loan.loanAmount)}</strong></dd>
              <dt>Tỷ lệ cho vay (LTV)</dt>
              <dd>
                <Badge text={`${loan.ltvPct}%`} css={loan.ltvPct > (bank?.maxLtvPct ?? 85) ? 'danger' : 'primary'} />
                <span className="muted" style={{ marginLeft: 6, fontSize: 12 }}>Tối đa {bank?.maxLtvPct ?? 85}%</span>
              </dd>
              <dt>Kỳ hạn vay</dt><dd>{loan.termMonths} tháng (Tối đa {bank?.maxTermMonths ?? 96} tháng)</dd>
              <dt>Lãi suất ưu đãi</dt><dd>{loan.interestRatePct}% / năm</dd>
              <dt>Số Thư bảo lãnh</dt><dd>{loan.guaranteeNo ? <span className="pill">{loan.guaranteeNo}</span> : 'Chưa phát hành'}</dd>
              <dt>Giá trị bảo lãnh</dt><dd>{loan.guaranteeAmount > 0 ? fmtMoney(loan.guaranteeAmount) : '—'}</dd>
              <dt>Ngày nộp hồ sơ</dt><dd>{fmtDateTime(loan.createdAt)}</dd>
              <dt>Ngày giải ngân</dt><dd>{fmtDateTime(loan.disbursedAt)}</dd>
              <dt>Ghi chú tín dụng</dt><dd>{loan.note || '—'}</dd>
            </dl>
          </div>
        </div>
      )}

      {/* TAB 2: INSTALLMENT SCHEDULE */}
      {tab === 'schedule' && (
        <div className="card">
          <div className="toolbar" style={{ marginBottom: 12 }}>
            <div>
              <h2 style={{ margin: 0 }}>Bảng tính Lịch trả góp Dự kiến — {loan.loanNo}</h2>
              <div className="muted" style={{ fontSize: 12.5 }}>
                Vay {fmtMoney(loan.loanAmount)} · {loan.termMonths} tháng · Lãi suất {loan.interestRatePct}%/năm
              </div>
            </div>
            <div className="sp" />
            <div className="actions">
              <button type="button" className={`btn xs ${schedMode === 'declining' ? '' : 'gray'}`} onClick={() => setSchedMode('declining')}>
                Dư nợ giảm dần
              </button>
              <button type="button" className={`btn xs ${schedMode === 'annuity' ? '' : 'gray'}`} onClick={() => setSchedMode('annuity')}>
                Trả góp đều (Annuity)
              </button>
              <button type="button" className="btn ghost xs" onClick={() => setShowAllMonths(v => !v)}>
                {showAllMonths ? 'Thu gọn 12 kỳ đầu' : `Xem đủ ${schedule.rows.length} kỳ`}
              </button>
            </div>
          </div>

          <div className="grid kpis" style={{ marginBottom: 12 }}>
            <div className="kpi">
              <div className="v" style={{ fontSize: 17 }}>{fmtMoney(schedule.firstMonth)}</div>
              <div className="l">Thanh toán tháng đầu</div>
            </div>
            <div className="kpi">
              <div className="v" style={{ fontSize: 17 }}>{fmtMoney(schedule.lastMonth)}</div>
              <div className="l">Thanh toán tháng cuối</div>
            </div>
            <div className="kpi">
              <div className="v" style={{ fontSize: 17, color: 'var(--warning)' }}>{fmtMoney(schedule.totalInterest)}</div>
              <div className="l">Tổng tiền lãi dự kiến</div>
            </div>
            <div className="kpi">
              <div className="v" style={{ fontSize: 17, color: 'var(--brand)' }}>{fmtMoney(schedule.totalPaid)}</div>
              <div className="l">Tổng gốc + lãi toàn kỳ</div>
            </div>
          </div>

          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead>
                <tr>
                  <th>Kỳ trả</th>
                  <th className="right">Dư nợ đầu kỳ</th>
                  <th className="right">Tiền gốc</th>
                  <th className="right">Tiền lãi</th>
                  <th className="right">Tổng trả tháng</th>
                  <th className="right">Dư nợ cuối kỳ</th>
                </tr>
              </thead>
              <tbody>
                {visibleSchedule.map(r => (
                  <tr key={r.month}>
                    <td><strong>Tháng {r.month}</strong></td>
                    <td className="right">{fmtMoney(r.openBal)}</td>
                    <td className="right">{fmtMoney(r.principal)}</td>
                    <td className="right">{fmtMoney(r.interest)}</td>
                    <td className="right"><strong style={{ color: 'var(--brand)' }}>{fmtMoney(r.payment)}</strong></td>
                    <td className="right">{fmtMoney(r.closeBal)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {!showAllMonths && schedule.rows.length > 12 && (
            <div style={{ marginTop: 10, textAlign: 'center' }}>
              <button type="button" className="btn ghost sm" onClick={() => setShowAllMonths(true)}>
                Hiển thị toàn bộ {schedule.rows.length} kỳ trả góp
              </button>
            </div>
          )}
        </div>
      )}

      {/* TAB 3: BANK WORKFLOW & DISBURSEMENT */}
      {tab === 'workflow' && (
        <div className="grid-2">
          <div className="card">
            <h2>Xử lý Phê duyệt &amp; Chuyển trạng thái Ngân hàng</h2>
            {isClosed ? (
              <div className={loan.status === 'Disbursed' ? 'flash ok' : 'flash err'}>
                {loan.status === 'Disbursed'
                  ? `Hồ sơ vay ${loan.loanNo} đã giải ngân thành công ${fmtMoney(loan.loanAmount)} lúc ${fmtDateTime(loan.disbursedAt)}.`
                  : `Hồ sơ vay ${loan.loanNo} đã bị ngân hàng từ chối: ${loan.rejectReason || '—'}`}
              </div>
            ) : (
              <div className="fp-box">
                <Field label="Số Thư bảo lãnh Ngân hàng">
                  <input value={guaranteeNo} onChange={e => setGuaranteeNo(e.target.value)} placeholder={`BL-${loan.bankCode}-${loan.dealCode}`} />
                </Field>
                <Field label="Ghi chú thẩm định / giải ngân">
                  <textarea rows={2} value={actionNote} onChange={e => setActionNote(e.target.value)} placeholder="Ghi chú hồ sơ chứng minh thu nhập, CIC, đăng ký thế chấp..." />
                </Field>
                <div className="actions" style={{ justifyContent: 'flex-start', marginTop: 12 }}>
                  {(loan.status === 'CollectingDocs' || loan.status === 'Submitted') && (
                    <button type="button" className="btn ghost sm" disabled={saving} onClick={() => runTransition('Appraised')}>
                      Xác nhận Thẩm định (Appraised)
                    </button>
                  )}
                  {(loan.status === 'Submitted' || loan.status === 'Appraised') && (
                    <button type="button" className="btn teal sm" disabled={saving} onClick={() => runTransition('GuaranteeIssued')}>
                      Cấp Thư Bảo lãnh (Mở khóa PDI)
                    </button>
                  )}
                  {loan.status === 'GuaranteeIssued' && (
                    <button type="button" className="btn ghost sm" disabled={saving} onClick={() => runTransition('MortgageRegistered')}>
                      Đã Đăng ký Thế chấp
                    </button>
                  )}
                  {(loan.status === 'Appraised' || loan.status === 'GuaranteeIssued' || loan.status === 'MortgageRegistered') && (
                    <button type="button" className="btn sm" disabled={saving} onClick={() => runTransition('Disbursed')}>
                      Giải ngân (Tự tạo Phiếu thu)
                    </button>
                  )}
                  <button type="button" className="btn danger sm" disabled={saving} onClick={() => setShowReject(v => !v)}>
                    {showReject ? 'Đóng khung Từ chối' : 'Từ chối Hồ sơ'}
                  </button>
                </div>

                {showReject && (
                  <div className="fp-danger-box">
                    <Field label="Lý do Ngân hàng từ chối tín dụng *">
                      <textarea rows={2} value={rejectReason} onChange={e => setRejectReason(e.target.value)} placeholder="VD: CIC nhóm 2, không đủ thu nhập chứng minh..." />
                    </Field>
                    <div className="actions" style={{ marginTop: 10 }}>
                      <button type="button" className="btn gray xs" onClick={() => setShowReject(false)}>Hủy</button>
                      <button type="button" className="btn danger xs" disabled={saving} onClick={() => runTransition('Rejected')}>
                        Xác nhận Từ chối
                      </button>
                    </div>
                  </div>
                )}
              </div>
            )}

            <div className="section-t">Phiếu thu gắn với Deal {loan.dealCode}</div>
            <div className="table-wrap" style={{ marginBottom: 0 }}>
              <table>
                <thead>
                  <tr>
                    <th>Số phiếu</th>
                    <th>Loại</th>
                    <th className="right">Số tiền</th>
                    <th>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {dealPayments.map(p => (
                    <tr key={p.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/payments/${p.id}`)}>
                      <td><Link to={`/payments/${p.id}`} onClick={e => e.stopPropagation()}><strong>{p.receiptNo}</strong></Link></td>
                      <td><Badge text={p.receiptType} css={p.receiptType === 'BankDisbursement' ? 'success' : 'primary'} /></td>
                      <td className="right"><strong>{fmtMoney(p.amount)}</strong></td>
                      <td><Badge text={p.verificationStatus} css={p.verificationStatus === 'Verified' ? 'success' : 'warning'} /></td>
                    </tr>
                  ))}
                  {dealPayments.length === 0 && (
                    <tr><td colSpan={4} className="muted">Chưa có phiếu thu nào cho thương vụ này.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h2>Nhật ký Kiểm toán Hồ sơ Vay ({audits.length})</h2>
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
