import React, { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, fmtMoney } from '../api'
import { Badge, Flash } from '../components/Common'

export default function ReportsPage({ orgVersion, notify }) {
  const [data, setData] = useState(null)
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [salesPerson, setSalesPerson] = useState('')
  const [err, setErr] = useState('')

  const load = () => {
    setErr('')
    api.conversionFunnelReport({ from, to, salesPerson })
      .then(r => setData(r.data))
      .catch(e => setErr(e.message))
  }

  useEffect(() => { load() }, [orgVersion])

  const exportParams = { from, to, salesPerson }

  if (!data) return err ? <Flash msg={{ ok: false, text: err }} /> : <p className="muted">Đang tổng hợp báo cáo BI…</p>

  const maxReached = Math.max(1, ...(data.stages || []).map(s => s.reachedCount))
  const maxSrcRev = Math.max(1, ...(data.sourceRoi || []).map(s => s.totalRevenue))

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Báo cáo BI Phễu Chuyển đổi &amp; Biên Lợi nhuận</h1>
        <div className="sp" />
        <input type="date" style={{ maxWidth: 145 }} value={from} onChange={e => setFrom(e.target.value)} title="Từ ngày" />
        <input type="date" style={{ maxWidth: 145 }} value={to} onChange={e => setTo(e.target.value)} title="Đến ngày" />
        <input style={{ maxWidth: 155 }} placeholder="Lọc NV Sale…" value={salesPerson} onChange={e => setSalesPerson(e.target.value)} />
        <button className="btn ghost sm" onClick={load}>Áp dụng lọc</button>
        <button className="btn teal sm" onClick={() => api.exportConversionFunnelExcel(exportParams).catch(e => notify(false, e.message))}>
          Xuất BI Excel (.xlsx)
        </button>
        <button className="btn blue sm" onClick={() => api.exportConversionFunnelPdf(exportParams).catch(e => notify(false, e.message))}>
          In Báo cáo BI (.pdf)
        </button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi"><div className="v">{data.totalLeads}</div><div className="l">Tổng Lead ({data.activeLeads} đang theo)</div></div>
        <div className="kpi"><div className="v" style={{ color: 'var(--success)' }}>{data.winRatePct}%</div><div className="l">Tỷ lệ chốt (Win Rate · {data.deliveredCount} xe)</div></div>
        <div className="kpi"><div className="v">{data.avgCycleDays} ngày</div><div className="l">Chu kỳ bán hàng TB</div></div>
        <div className="kpi"><div className="v" style={{ fontSize: 19 }}>{fmtMoney(data.totalGrossRevenue)}</div><div className="l">Doanh thu hiệu lực (sau CK)</div></div>
        <div className="kpi"><div className="v" style={{ color: 'var(--warning)' }}>{data.discountLeakagePct}%</div><div className="l">Rò rỉ Chiết khấu ({fmtMoney(data.totalDiscount)})</div></div>
        <div className="kpi"><div className="v" style={{ color: 'var(--brand)', fontSize: 19 }}>{fmtMoney(data.estimatedGrossMargin)}</div><div className="l">Lãi gộp ước tính ({data.marginPct}%)</div></div>
      </div>

      <div className="grid-2">
        {/* SVG Funnel Chart */}
        <div className="card">
          <h2>Biểu đồ Phễu Chuyển đổi 7 Giai đoạn</h2>
          <svg viewBox="0 0 600 285" style={{ width: '100%', height: 'auto', display: 'block' }} role="img" aria-label="Biểu đồ phễu chuyển đổi 7 giai đoạn">
            {(data.stages || []).map((s, idx) => {
              const y = 10 + idx * 38
              const barW = Math.max(24, Math.round((s.reachedCount / maxReached) * 320))
              return (
                <g key={s.stage}>
                  <text x="0" y={y + 20} fontSize="12" fontWeight="600" fill="#1e293b">{s.stageName}</text>
                  <rect x="175" y={y + 4} width="320" height="24" rx="5" fill="#f1f5f9" />
                  <rect x="175" y={y + 4} width={barW} height="24" rx="5" fill={idx === 6 ? '#16a34a' : '#0f766e'} />
                  <text x="183" y={y + 20} fontSize="11.5" fontWeight="700" fill={barW > 65 ? '#ffffff' : '#0f172a'}>
                    {s.reachedCount} KH ({s.conversionFromTopPct}%)
                  </text>
                  <text x="595" y={y + 20} textAnchor="end" fontSize="11.5" fontWeight="600" fill="#64748b">
                    Bước trước: {s.conversionFromPrevPct}%
                  </text>
                </g>
              )
            })}
          </svg>
        </div>

        {/* SVG Lead Source ROI Chart */}
        <div className="card">
          <h2>Doanh thu &amp; Hiệu quả theo Nguồn Lead (ROI)</h2>
          <svg viewBox="0 0 600 220" style={{ width: '100%', height: 'auto', display: 'block', marginBottom: 10 }} role="img" aria-label="Biểu đồ ROI theo nguồn Lead">
            {(data.sourceRoi || []).map((s, idx) => {
              const y = 12 + idx * 39
              const barW = Math.max(12, Math.round((s.totalRevenue / maxSrcRev) * 300))
              return (
                <g key={s.source}>
                  <text x="0" y={y + 19} fontSize="12" fontWeight="600" fill="#1e293b">{s.sourceName}</text>
                  <rect x="120" y={y + 4} width="300" height="22" rx="5" fill="#eef2ff" />
                  <rect x="120" y={y + 4} width={barW} height="22" rx="5" fill="#0284c7" />
                  <text x="430" y={y + 19} fontSize="11.5" fontWeight="600" fill="#0f172a">
                    {s.leadsCount} Lead · {s.deliveredCount} Giao · {fmtMoney(s.totalRevenue)}
                  </text>
                </g>
              )
            })}
          </svg>
        </div>
      </div>

      {/* Revenue, Margin & Discount Leakage by Model */}
      <div className="card">
        <h2>Doanh thu thuần, Rò rỉ Chiết khấu &amp; Biên lợi nhuận theo Mẫu xe</h2>
        <div className="table-wrap" style={{ marginBottom: 0 }}>
          <table>
            <thead>
              <tr>
                <th>Mẫu xe</th>
                <th className="right">Báo giá / Cọc / Giao</th>
                <th className="right">Giá niêm yết</th>
                <th className="right">Chiết khấu</th>
                <th className="right">% CK</th>
                <th className="right">Doanh thu thuần (trước VAT)</th>
                <th className="right">Lãi gộp ước tính</th>
              </tr>
            </thead>
            <tbody>
              {(data.modelMetrics || []).map(m => (
                <tr key={m.modelId}>
                  <td><strong>{m.modelName}</strong> <span className="pill">{m.modelCode}</span></td>
                  <td className="right">{m.unitsQuoted} / {m.unitsDeposited} / <strong>{m.unitsDelivered}</strong></td>
                  <td className="right">{fmtMoney(m.listValue)}</td>
                  <td className="right">{fmtMoney(m.totalDiscount)}</td>
                  <td className="right"><Badge text={`${m.discountLeakagePct}%`} css={m.discountLeakagePct > 5 ? 'warning' : 'info'} /></td>
                  <td className="right">{fmtMoney(m.netRevenue)}</td>
                  <td className="right" style={{ color: 'var(--success)', fontWeight: 700 }}>{fmtMoney(m.estimatedMargin)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Delivery & Inventory Status */}
      <div className="card">
        <h2>Tình trạng Hồ sơ Giao xe &amp; Điều kiện PDI ({(data.deliveryPipeline || []).length} hồ sơ)</h2>
        <div className="table-wrap" style={{ marginBottom: 0 }}>
          <table>
            <thead>
              <tr>
                <th>Mã Deal</th>
                <th>Khách hàng</th>
                <th>Mẫu xe</th>
                <th>VIN</th>
                <th>Trạng thái</th>
                <th>PDI</th>
                <th>Điều kiện Giao xe</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {(data.deliveryPipeline || []).map(p => (
                <tr key={p.dealId}>
                  <td><strong>{p.dealCode}</strong></td>
                  <td>{p.customerName}</td>
                  <td>{p.modelName}</td>
                  <td>{p.vin || '—'}</td>
                  <td><Badge text={p.statusText} css={p.isReadyForHandover ? 'success' : 'warning'} /></td>
                  <td>{p.pdiPassedCount}/{p.pdiTotalCount}</td>
                  <td style={{ fontSize: 12 }}>
                    {p.isReadyForHandover
                      ? <span style={{ color: 'var(--success)', fontWeight: 600 }}>Đủ điều kiện bàn giao</span>
                      : <span style={{ color: 'var(--danger)' }}>{p.blockingReasons.join(' · ')}</span>}
                  </td>
                  <td className="right">
                    <Link className="btn ghost xs" to={`/handover?dealId=${p.dealId}`}>Checklist PDI →</Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </>
  )
}
