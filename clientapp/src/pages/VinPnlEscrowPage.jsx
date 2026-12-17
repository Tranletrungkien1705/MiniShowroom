import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Flash, Modal } from '../components/Common'
import {
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaFloatingBulkBar,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable,
  useVinaPageExport
} from '../vinacore-ui/index.js'

const ESCROW_STEPS = [
  { code: 'PendingDocs', short: 'Hồ sơ', label: 'Chờ hoàn thiện hồ sơ', badge: 'secondary' },
  { code: 'CavetSubmitted', short: 'Cà vẹt', label: 'Đã nộp giấy hẹn cà vẹt', badge: 'info' },
  { code: 'BankApproved', short: 'NH duyệt', label: 'Ngân hàng đã duyệt giải ngân', badge: 'warning' },
  { code: 'Disbursed', short: 'Giải ngân', label: 'Đã giải ngân 3 bên', badge: 'success' }
]

const ESCROW_FIELD_LABELS = {
  escrowDisbursementStatus: 'Mã trạng thái Escrow',
  escrowStatusLabel: 'Trạng thái giải ngân 3 bên',
  cavetAppointmentStatus: 'Tình trạng giấy hẹn cà vẹt',
  insuranceLinked: 'Liên kết bảo hiểm vật chất',
  guaranteeLetterNo: 'Số thư bảo lãnh ngân hàng',
  loanAmountVnd: 'Giá trị khoản vay (VNĐ)',
  fiCommissionVnd: 'Hoa hồng F&I (VNĐ)',
  updatedBy: 'Người cập nhật',
  note: 'Ghi chú kiểm soát'
}

const UNIT_STATUS_VI = {
  InStock: { text: 'Tồn kho', css: 'secondary' },
  Reserved: { text: 'Giữ chỗ 48h', css: 'info' },
  SoldPendingDelivery: { text: 'Chờ giao xe', css: 'warning' },
  Delivered: { text: 'Đã giao xe', css: 'success' }
}

function fmtCompactVnd(val) {
  const n = Number(val || 0)
  const abs = Math.abs(n)
  const sign = n < 0 ? '-' : ''
  if (abs >= 1_000_000_000) return `${sign}${(abs / 1_000_000_000).toFixed(2)} tỷ`
  if (abs >= 1_000_000) return `${sign}${(abs / 1_000_000).toFixed(1)} tr`
  return fmtMoney(n)
}

function fmtSignedMoney(val) {
  const n = Number(val || 0)
  const prefix = n > 0 ? '+' : ''
  return `${prefix}${fmtMoney(n)}`
}

export default function VinPnlEscrowPage({ orgVersion, notify }) {
  const [tab, setTab] = useState('pnl')
  const [summary, setSummary] = useState(null)
  const [loadingSummary, setLoadingSummary] = useState(true)
  const [err, setErr] = useState('')

  // Tab 1: VIN Unit P&L state
  const [units, setUnits] = useState([])
  const [models, setModels] = useState([])
  const [loadingUnits, setLoadingUnits] = useState(true)
  const [unitQ, setUnitQ] = useState('')
  const [unitModel, setUnitModel] = useState('')
  const [unitOnlyRisk, setUnitOnlyRisk] = useState(false)
  const [unitRiskType, setUnitRiskType] = useState('')

  // Real-time Margin Simulator state
  const [simUnit, setSimUnit] = useState(null)
  const [simDiscount, setSimDiscount] = useState(0)
  const [simFreeAcc, setSimFreeAcc] = useState(0)
  const [simExtraDays, setSimExtraDays] = useState(0)
  const [simSellingPrice, setSimSellingPrice] = useState(0)
  const [simResult, setSimResult] = useState(null)
  const [simBusy, setSimBusy] = useState(false)
  const [simErr, setSimErr] = useState('')

  // Tab 2: 3-Party Bank Escrow state
  const [escrows, setEscrows] = useState([])
  const [escrowStatusCounts, setEscrowStatusCounts] = useState({})
  const [banks, setBanks] = useState([])
  const [loadingEscrows, setLoadingEscrows] = useState(true)
  const [escrowQ, setEscrowQ] = useState('')
  const [escrowStatus, setEscrowStatus] = useState('')
  const [escrowBank, setEscrowBank] = useState('')
  const [selectedIds, setSelectedIds] = useState([])
  const [advancingId, setAdvancingId] = useState(null)
  const [batchBusy, setBatchBusy] = useState(false)

  // Audit Diff Drawer state
  const [auditDrawer, setAuditDrawer] = useState({
    open: false,
    title: '',
    subtitle: '',
    entries: []
  })

  const loadSummary = useCallback(async () => {
    setLoadingSummary(true)
    try {
      const r = await api.vinPnlSummary()
      setSummary(r.data)
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoadingSummary(false)
    }
  }, [])

  const loadUnits = useCallback(async () => {
    setLoadingUnits(true)
    setErr('')
    try {
      const r = await api.vinPnlUnits({
        q: unitQ,
        model: unitModel,
        onlyRisk: unitOnlyRisk ? 'true' : '',
        riskType: unitRiskType
      })
      setUnits(r.data?.items || [])
      if (Array.isArray(r.data?.models)) setModels(r.data.models)
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoadingUnits(false)
    }
  }, [unitQ, unitModel, unitOnlyRisk, unitRiskType])

  const loadEscrows = useCallback(async () => {
    setLoadingEscrows(true)
    setErr('')
    try {
      const r = await api.vinPnlEscrow({
        q: escrowQ,
        status: escrowStatus,
        bank: escrowBank
      })
      setEscrows(r.data?.items || [])
      setEscrowStatusCounts(r.data?.statusCounts || {})
      if (Array.isArray(r.data?.banks)) setBanks(r.data.banks)
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoadingEscrows(false)
    }
  }, [escrowQ, escrowStatus, escrowBank])

  useEffect(() => { loadSummary() }, [loadSummary, orgVersion])
  useEffect(() => { loadUnits() }, [loadUnits, orgVersion])
  useEffect(() => { loadEscrows() }, [loadEscrows, orgVersion])

  // Page-level Excel/PDF export integration
  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (tab === 'escrow') {
      const payload = {
        title: 'Danh sách Hợp đồng Vay Ngân hàng 3 bên (Escrow & F&I)',
        subtitle: `${escrows.length} hồ sơ vay 3 bên · Tổng giải ngân ${fmtMoney(summary?.totalEscrowDisbursedVnd)}`,
        columns: ['Mã HĐ', 'Số khung VIN', 'Mẫu xe', 'Khách hàng', 'Ngân hàng', 'Số tiền vay', 'LTV %', 'Hẹn cà vẹt', 'Bảo hiểm', 'Trạng thái Escrow', 'Hoa hồng F&I'],
        rows: escrows.map(d => [
          d.dealCode, d.vin, d.modelName, d.customerName, d.bankName,
          d.loanAmountVnd, `${d.ltvPct}%`, d.cavetAppointmentStatus,
          d.insuranceLinked ? `Đã gắn (${d.insuranceProvider})` : 'Chưa gắn',
          d.escrowStatusLabel, d.fiCommissionVnd
        ])
      }
      return {
        title: payload.title,
        onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-Escrow3Ben-${today}.xlsx` }),
        onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-Escrow3Ben-${today}.pdf` })
      }
    }

    const payload = {
      title: 'Báo cáo Thác nước Lãi/Lỗ Từng Số khung VIN & Lãi vay Floorplan',
      subtitle: `${units.length} xe · Tổng lãi ròng ${fmtMoney(summary?.totalNetProfitVnd)}`,
      columns: ['Số khung VIN', 'Mẫu xe', 'Giá bán', 'Giá vốn CIF', 'Lãi gộp', 'Ngày tồn/Ân hạn', 'Lãi Floorplan', 'KM + PK tặng', 'OEM + F&I', 'Lãi ròng VIN', 'Biên LN %', 'Cảnh báo'],
      rows: units.map(u => [
        u.vin, u.modelName, u.sellingPriceVnd, u.cifCostVnd, u.grossMarginVnd,
        `${u.floorplanDaysInStock}/${u.floorplanGraceDays} ngày`, u.floorplanInterestVnd,
        u.promoDiscountVnd + u.freeAccessoriesVnd, u.oemRebateVnd + u.fiInsuranceKickbackVnd,
        u.netUnitProfitVnd, `${u.netMarginPct}%`,
        u.negativeMarginWarning ? 'ÂM BIÊN LỢI NHUẬN' : (u.floorplanOverdueAlert ? 'QUÁ HẠN FLOORPLAN' : 'An toàn')
      ])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-LaiLoVIN-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-LaiLoVIN-${today}.pdf` })
    }
  }, [tab, units, escrows, summary])

  // Simulator helpers
  const runSimulation = useCallback(async (targetUnit, discount, freeAcc, extraDays, sellingPrice) => {
    if (!targetUnit) return
    setSimBusy(true)
    setSimErr('')
    try {
      const r = await api.simulateVinMargin({
        vinId: targetUnit.id,
        proposedDiscountVnd: Number(discount) || 0,
        proposedFreeAccessoriesVnd: Number(freeAcc) || 0,
        extraFloorplanDays: Number(extraDays) || 0,
        proposedSellingPriceVnd: Number(sellingPrice) > 0 ? Number(sellingPrice) : targetUnit.sellingPriceVnd
      })
      setSimResult(r.data)
    } catch (e) {
      setSimErr(e.message)
    } finally {
      setSimBusy(false)
    }
  }, [])

  const openSimulator = (u) => {
    if (!u) return
    setSimUnit(u)
    setSimDiscount(u.promoDiscountVnd)
    setSimFreeAcc(u.freeAccessoriesVnd)
    setSimExtraDays(0)
    setSimSellingPrice(u.sellingPriceVnd)
    setSimResult(null)
    setSimErr('')
    runSimulation(u, u.promoDiscountVnd, u.freeAccessoriesVnd, 0, u.sellingPriceVnd)
  }

  // Escrow single advance + audit diff
  const handleAdvanceEscrow = async (deal) => {
    if (!deal?.canAdvance || advancingId) return
    setAdvancingId(deal.id)
    try {
      const r = await api.advanceEscrowDisbursement(deal.id, {
        insuranceLinked: true
      })
      notify(true, r.data?.message || `Đã chuyển trạng thái hồ sơ ${deal.dealCode}.`)
      await Promise.all([loadEscrows(), loadSummary()])
      const auditRes = await api.vinPnlEscrowAudit(deal.id)
      setAuditDrawer({
        open: true,
        title: `Lịch sử kiểm toán · ${deal.dealCode}`,
        subtitle: `${deal.bankName} · VIN ${deal.vin} · KH ${deal.customerName}`,
        entries: auditRes.data?.entries || (r.data?.auditEntry ? [r.data.auditEntry] : [])
      })
    } catch (e) {
      notify(false, e.message)
    } finally {
      setAdvancingId(null)
    }
  }

  const handleOpenAudit = async (deal) => {
    try {
      const r = await api.vinPnlEscrowAudit(deal.id)
      setAuditDrawer({
        open: true,
        title: `Lịch sử kiểm toán · ${deal.dealCode}`,
        subtitle: `${deal.bankName} · VIN ${deal.vin} · KH ${deal.customerName}`,
        entries: r.data?.entries || []
      })
    } catch (e) {
      notify(false, e.message)
    }
  }

  const handleBatchDisburse = async () => {
    if (selectedIds.length === 0 || batchBusy) return
    setBatchBusy(true)
    try {
      const r = await api.batchDisburseEscrow({
        ids: selectedIds,
        note: `Giải ngân hàng loạt ${selectedIds.length} hợp đồng Escrow 3 bên từ bảng điều khiển F&I`
      })
      notify(true, r.data?.message || 'Đã giải ngân hàng loạt.')
      setSelectedIds([])
      await Promise.all([loadEscrows(), loadSummary()])
      if (Array.isArray(r.data?.auditEntries) && r.data.auditEntries.length > 0) {
        setAuditDrawer({
          open: true,
          title: `Biên bản Diff Giải ngân Hàng loạt (${r.data.updatedCount} HĐ)`,
          subtitle: `Tổng giá trị giải ngân: ${fmtMoney(r.data.totalDisbursedVnd)}`,
          entries: r.data.auditEntries
        })
      }
    } catch (e) {
      notify(false, e.message)
    } finally {
      setBatchBusy(false)
    }
  }

  const toggleSelectDeal = (id) => {
    setSelectedIds(prev => prev.includes(id) ? prev.filter(x => x !== id) : [...prev, id])
  }

  const undisbursedEscrows = useMemo(
    () => escrows.filter(e => e.escrowDisbursementStatus !== 'Disbursed'),
    [escrows]
  )

  const toggleSelectAllEscrows = () => {
    if (selectedIds.length === undisbursedEscrows.length && undisbursedEscrows.length > 0) {
      setSelectedIds([])
    } else {
      setSelectedIds(undisbursedEscrows.map(e => e.id))
    }
  }

  const kpiItems = useMemo(() => {
    const s = summary || {}
    return [
      {
        key: 'net-profit',
        label: 'Tổng lãi ròng đội xe (VIN P&L)',
        value: fmtCompactVnd(s.totalNetProfitVnd),
        delta: `Biên TB ${s.avgNetMarginPct ?? 0}%`,
        deltaType: (s.totalNetProfitVnd ?? 0) >= 0 ? 'up' : 'down',
        tone: (s.totalNetProfitVnd ?? 0) >= 0 ? 'success' : 'danger',
        subtext: `${s.totalUnits ?? 0} số khung VIN đang theo dõi`,
        onClick: () => { setTab('pnl'); setUnitOnlyRisk(false); setUnitRiskType('') }
      },
      {
        key: 'negative-margin',
        label: 'Xe âm biên lợi nhuận (Cảnh báo đỏ)',
        value: `${s.negativeMarginCount ?? 0} xe`,
        delta: (s.negativeMarginCount ?? 0) > 0 ? 'Chặn duyệt bán lỗ' : 'Không có xe lỗ',
        deltaType: (s.negativeMarginCount ?? 0) > 0 ? 'down' : 'up',
        tone: (s.negativeMarginCount ?? 0) > 0 ? 'danger' : 'success',
        subtext: 'Bấm để lọc ngay các VIN bị âm biên',
        active: tab === 'pnl' && unitRiskType === 'negative',
        onClick: () => { setTab('pnl'); setUnitOnlyRisk(false); setUnitRiskType('negative') }
      },
      {
        key: 'floorplan-interest',
        label: 'Lãi vay Floorplan đang chạy',
        value: fmtCompactVnd(s.totalFloorplanInterestVnd),
        delta: `${s.floorplanOverdueCount ?? 0} xe quá ân hạn`,
        deltaType: (s.floorplanOverdueCount ?? 0) > 0 ? 'down' : 'up',
        tone: 'warning',
        subtext: 'Lãi tính sau số ngày ân hạn 0% của NH',
        active: tab === 'pnl' && unitRiskType === 'floorplan',
        onClick: () => { setTab('pnl'); setUnitOnlyRisk(false); setUnitRiskType('floorplan') }
      },
      {
        key: 'escrow-disbursed',
        label: 'Giải ngân Escrow 3 bên & F&I',
        value: fmtCompactVnd(s.totalEscrowDisbursedVnd),
        delta: `HH F&I ${fmtCompactVnd(s.totalFiCommissionVnd)}`,
        deltaType: 'up',
        tone: 'brand',
        subtext: `${s.escrowDisbursedCount ?? 0}/${s.escrowTotalCount ?? 0} HĐ đã về tiền · Danh mục ${fmtCompactVnd(s.totalEscrowPipelineVnd)}`,
        active: tab === 'escrow',
        onClick: () => setTab('escrow')
      }
    ]
  }, [summary, tab, unitRiskType])

  const pnlSavedViews = useMemo(() => [
    { id: 'v_neg', name: 'Cảnh báo bán lỗ', filters: { onlyRisk: false, riskType: 'negative', model: '' }, isPinned: true, count: summary?.negativeMarginCount },
    { id: 'v_fp', name: 'Quá hạn Floorplan', filters: { onlyRisk: false, riskType: 'floorplan', model: '' }, isPinned: true, count: summary?.floorplanOverdueCount },
    { id: 'v_risk', name: 'Tất cả xe rủi ro', filters: { onlyRisk: true, riskType: '', model: '' }, isPinned: false },
    { id: 'v_good', name: 'Biên lợi nhuận an toàn', filters: { onlyRisk: false, riskType: 'healthy', model: '' }, isPinned: false }
  ], [summary])

  const escrowSavedViews = useMemo(() => [
    { id: 'e_pending', name: 'Chờ hồ sơ', filters: { status: 'PendingDocs', bank: '' }, isPinned: true, count: escrowStatusCounts.PendingDocs },
    { id: 'e_cavet', name: 'Đã nộp hẹn cà vẹt', filters: { status: 'CavetSubmitted', bank: '' }, isPinned: true, count: escrowStatusCounts.CavetSubmitted },
    { id: 'e_approved', name: 'NH đã duyệt · Chờ giải ngân', filters: { status: 'BankApproved', bank: '' }, isPinned: true, count: escrowStatusCounts.BankApproved },
    { id: 'e_disbursed', name: 'Đã giải ngân 3 bên', filters: { status: 'Disbursed', bank: '' }, isPinned: false, count: escrowStatusCounts.Disbursed }
  ], [escrowStatusCounts])

  const maxWaterfallAbs = useMemo(() => {
    if (!simResult?.waterfallSteps?.length) return 1
    return Math.max(...simResult.waterfallSteps.map(s => Math.abs(Number(s.amountVnd || 0))), 1)
  }, [simResult])

  return (
    <div data-no-row-detail="true" style={{ maxWidth: '100%', minWidth: 0 }}>
      <div className="toolbar" style={{ marginBottom: 12 }}>
        <div>
          <h1 style={{ margin: 0 }}>Lãi Lỗ Từng Số Khung (VIN P&amp;L) &amp; Hợp đồng Vay 3 Bên (Escrow F&amp;I)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>
            Kiểm soát thác nước lợi nhuận từng VIN, cảnh báo lãi vay Floorplan quá hạn, chặn duyệt bán lỗ và theo dõi giải ngân phong tỏa 3 bên.
          </div>
        </div>
        <div className="sp" />
        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
          <button
            type="button"
            className={`btn sm ${tab === 'pnl' ? '' : 'ghost'}`}
            onClick={() => setTab('pnl')}
          >
            1. Thác nước Lãi/Lỗ từng VIN &amp; Mô phỏng Giảm giá
          </button>
          <button
            type="button"
            className={`btn sm ${tab === 'escrow' ? '' : 'ghost'}`}
            onClick={() => setTab('escrow')}
          >
            2. Hợp đồng Vay 3 bên (Escrow &amp; F&amp;I)
          </button>
        </div>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <VinaKpiStrip items={kpiItems} loading={loadingSummary && !summary} />

      {/* ═══════════════════════ TAB 1: VIN UNIT P&L WATERFALL ═══════════════════════ */}
      {tab === 'pnl' && (
        <section style={{ marginTop: 12 }}>
          <VinaSavedViewsBar
            appCode="minishowroom"
            screenKey="vin-pnl-waterfall"
            currentFilters={{ onlyRisk: unitOnlyRisk, riskType: unitRiskType, model: unitModel }}
            defaultViews={pnlSavedViews}
            onApplyView={(f) => {
              setUnitOnlyRisk(Boolean(f.onlyRisk))
              setUnitRiskType(f.riskType || '')
              setUnitModel(f.model || '')
            }}
            onResetFilters={() => {
              setUnitOnlyRisk(false)
              setUnitRiskType('')
              setUnitModel('')
              setUnitQ('')
            }}
          />

          <VinaListToolbar
            searchValue={unitQ}
            onSearchChange={setUnitQ}
            searchPlaceholder="Tìm số khung VIN (RLH, KMH, MHF...), mẫu xe, TVBH..."
            filters={[
              { key: 'all', label: 'Tất cả VIN', active: !unitOnlyRisk && !unitRiskType, onClick: () => { setUnitOnlyRisk(false); setUnitRiskType('') } },
              { key: 'risk', label: 'Chỉ xe rủi ro', active: unitOnlyRisk && !unitRiskType, onClick: () => { setUnitOnlyRisk(true); setUnitRiskType('') } },
              { key: 'negative', label: 'Âm biên lợi nhuận', count: summary?.negativeMarginCount, active: unitRiskType === 'negative', onClick: () => { setUnitOnlyRisk(false); setUnitRiskType('negative') } },
              { key: 'floorplan', label: 'Quá hạn Floorplan', count: summary?.floorplanOverdueCount, active: unitRiskType === 'floorplan', onClick: () => { setUnitOnlyRisk(false); setUnitRiskType('floorplan') } }
            ]}
            extra={
              <select
                aria-label="Lọc theo mẫu xe"
                value={unitModel}
                onChange={e => setUnitModel(e.target.value)}
                style={{ maxWidth: 210, height: 34 }}
              >
                <option value="">Tất cả mẫu xe</option>
                {models.map(m => (
                  <option key={m.code} value={m.code}>{m.name}</option>
                ))}
              </select>
            }
            primaryAction={{
              label: 'Mô phỏng duyệt giảm giá',
              icon: '⚡',
              disabled: units.length === 0,
              onClick: () => openSimulator(units.find(u => u.negativeMarginWarning) || units[0])
            }}
          />

          {loadingUnits ? (
            <VinaSkeletonTable rows={6} columns={8} />
          ) : units.length === 0 ? (
            <VinaEmptyState
              title="Không có số khung VIN nào khớp bộ lọc"
              description="Thử xóa từ khóa tìm kiếm hoặc đặt lại bộ lọc cảnh báo để xem toàn bộ kho xe showroom."
              action={{
                label: 'Đặt lại bộ lọc',
                onClick: () => { setUnitQ(''); setUnitModel(''); setUnitOnlyRisk(false); setUnitRiskType('') }
              }}
            />
          ) : (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Số khung VIN &amp; Mẫu xe</th>
                    <th className="right">Giá bán / CIF</th>
                    <th className="right">Lãi gộp</th>
                    <th className="right">Floorplan (Ngày tồn)</th>
                    <th className="right">KM + PK + HH</th>
                    <th className="right">OEM + F&amp;I</th>
                    <th className="right">Lãi ròng / Biên %</th>
                    <th>Cảnh báo biên</th>
                    <th className="right">Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {units.map(u => {
                    const st = UNIT_STATUS_VI[u.status] || { text: u.status, css: 'secondary' }
                    const commercialCost = u.promoDiscountVnd + u.freeAccessoriesVnd + u.salesCommissionVnd
                    const backEnd = u.oemRebateVnd + u.fiInsuranceKickbackVnd
                    return (
                      <tr
                        key={u.id}
                        style={u.negativeMarginWarning ? { background: '#fef2f2' } : undefined}
                      >
                        <td>
                          <div style={{ fontWeight: 700, fontFamily: 'ui-monospace, monospace', fontSize: 12.5 }}>{u.vin}</div>
                          <div style={{ fontWeight: 600 }}>{u.modelName}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>
                            {u.exteriorColor} · {u.branchName} · TVBH: {u.advisorName} <Badge text={st.text} css={st.css} />
                          </div>
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ fontWeight: 600 }}>{fmtMoney(u.sellingPriceVnd)}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>CIF: {fmtMoney(u.cifCostVnd)}</div>
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ fontWeight: 600 }}>{fmtMoney(u.grossMarginVnd)}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>PDI: -{fmtCompactVnd(u.freightPdiVnd)}</div>
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ fontWeight: 600, color: u.floorplanOverdueAlert ? '#b45309' : 'inherit' }}>
                            {u.floorplanInterestVnd > 0 ? `-${fmtMoney(u.floorplanInterestVnd)}` : '0 ₫'}
                          </div>
                          <div className="muted" style={{ fontSize: 11.5 }}>
                            {u.floorplanDaysInStock} / {u.floorplanGraceDays} ngày ({u.floorplanAnnualRatePct}%)
                          </div>
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ color: '#b91c1c' }}>-{fmtMoney(commercialCost)}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>
                            KM {fmtCompactVnd(u.promoDiscountVnd)} · PK {fmtCompactVnd(u.freeAccessoriesVnd)}
                          </div>
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ color: '#15803d', fontWeight: 600 }}>+{fmtMoney(backEnd)}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>
                            OEM {fmtCompactVnd(u.oemRebateVnd)} · F&amp;I {fmtCompactVnd(u.fiInsuranceKickbackVnd)}
                          </div>
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ fontWeight: 700, fontSize: 13.5, color: u.netUnitProfitVnd < 0 ? '#dc2626' : '#15803d' }}>
                            {fmtSignedMoney(u.netUnitProfitVnd)}
                          </div>
                          <div style={{ fontSize: 11.5, fontWeight: 600, color: u.belowMarginFloor ? '#dc2626' : '#475569' }}>
                            Biên: {u.netMarginPct}% (Sàn {u.minMarginFloorPct}%)
                          </div>
                        </td>
                        <td>
                          <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
                            {u.negativeMarginWarning && <Badge text="ÂM BIÊN LỢI NHUẬN" css="danger" />}
                            {!u.negativeMarginWarning && u.belowMarginFloor && <Badge text="Dưới sàn LN" css="warning" />}
                            {u.floorplanOverdueAlert && <Badge text={`Quá Floorplan +${u.floorplanOverdueDays} ngày`} css="warning" />}
                            {!u.negativeMarginWarning && !u.floorplanOverdueAlert && !u.belowMarginFloor && (
                              <Badge text="Biên chuẩn" css="success" />
                            )}
                          </div>
                        </td>
                        <td className="right">
                          <button type="button" className="btn xs" onClick={() => openSimulator(u)}>
                            Mô phỏng &amp; Thác nước
                          </button>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {/* ═══════════════════════ TAB 2: 3-PARTY BANK ESCROW (F&I) ═══════════════════════ */}
      {tab === 'escrow' && (
        <section style={{ marginTop: 12 }}>
          <VinaSavedViewsBar
            appCode="minishowroom"
            screenKey="bank-escrow-3party"
            currentFilters={{ status: escrowStatus, bank: escrowBank }}
            defaultViews={escrowSavedViews}
            onApplyView={(f) => {
              setEscrowStatus(f.status || '')
              setEscrowBank(f.bank || '')
              setSelectedIds([])
            }}
            onResetFilters={() => {
              setEscrowStatus('')
              setEscrowBank('')
              setEscrowQ('')
              setSelectedIds([])
            }}
          />

          <VinaListToolbar
            searchValue={escrowQ}
            onSearchChange={setEscrowQ}
            searchPlaceholder="Tìm mã HĐ, số khung VIN, khách hàng, SĐT, ngân hàng..."
            filters={[
              { key: 'all', label: 'Tất cả HĐ', active: !escrowStatus, onClick: () => setEscrowStatus('') },
              { key: 'PendingDocs', label: 'Chờ hồ sơ', count: escrowStatusCounts.PendingDocs, active: escrowStatus === 'PendingDocs', onClick: () => setEscrowStatus('PendingDocs') },
              { key: 'CavetSubmitted', label: 'Đã nộp cà vẹt', count: escrowStatusCounts.CavetSubmitted, active: escrowStatus === 'CavetSubmitted', onClick: () => setEscrowStatus('CavetSubmitted') },
              { key: 'BankApproved', label: 'NH đã duyệt', count: escrowStatusCounts.BankApproved, active: escrowStatus === 'BankApproved', onClick: () => setEscrowStatus('BankApproved') },
              { key: 'Disbursed', label: 'Đã giải ngân', count: escrowStatusCounts.Disbursed, active: escrowStatus === 'Disbursed', onClick: () => setEscrowStatus('Disbursed') }
            ]}
            extra={
              <select
                aria-label="Lọc theo ngân hàng"
                value={escrowBank}
                onChange={e => setEscrowBank(e.target.value)}
                style={{ maxWidth: 180, height: 34 }}
              >
                <option value="">Tất cả ngân hàng</option>
                {banks.map(b => (
                  <option key={b.code} value={b.code}>{b.name}</option>
                ))}
              </select>
            }
            primaryAction={{
              label: selectedIds.length > 0 ? `Giải ngân (${selectedIds.length})` : 'Chọn HĐ chờ giải ngân',
              icon: '✓',
              disabled: undisbursedEscrows.length === 0 || batchBusy,
              onClick: () => {
                if (selectedIds.length > 0) handleBatchDisburse()
                else setSelectedIds(undisbursedEscrows.map(d => d.id))
              }
            }}
          />

          {loadingEscrows ? (
            <VinaSkeletonTable rows={6} columns={8} />
          ) : escrows.length === 0 ? (
            <VinaEmptyState
              title="Không có hợp đồng vay 3 bên phù hợp"
              description="Thử đặt lại bộ lọc ngân hàng hoặc trạng thái giải ngân để xem toàn bộ danh sách Escrow F&I."
              action={{
                label: 'Xem tất cả hợp đồng',
                onClick: () => { setEscrowQ(''); setEscrowStatus(''); setEscrowBank('') }
              }}
            />
          ) : (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th style={{ width: 36 }}>
                      <input
                        type="checkbox"
                        aria-label="Chọn tất cả hồ sơ chưa giải ngân"
                        checked={undisbursedEscrows.length > 0 && selectedIds.length === undisbursedEscrows.length}
                        onChange={toggleSelectAllEscrows}
                      />
                    </th>
                    <th>Mã HĐ &amp; Khách hàng</th>
                    <th>VIN &amp; Mẫu xe</th>
                    <th>Ngân hàng &amp; LTV</th>
                    <th className="right">Khoản vay &amp; HH F&amp;I</th>
                    <th>Hẹn cà vẹt &amp; Bảo hiểm</th>
                    <th>Tiến độ giải ngân 3 bên</th>
                    <th className="right">Xử lý</th>
                  </tr>
                </thead>
                <tbody>
                  {escrows.map(d => {
                    const checked = selectedIds.includes(d.id)
                    const isDone = d.escrowDisbursementStatus === 'Disbursed'
                    const stMeta = ESCROW_STEPS[d.stepIndex] || ESCROW_STEPS[0]
                    return (
                      <tr key={d.id} style={checked ? { background: '#f0fdf4' } : undefined}>
                        <td>
                          <input
                            type="checkbox"
                            aria-label={`Chọn hồ sơ ${d.dealCode}`}
                            disabled={isDone}
                            checked={checked}
                            onChange={() => toggleSelectDeal(d.id)}
                          />
                        </td>
                        <td>
                          <div style={{ fontWeight: 700 }}>{d.dealCode}</div>
                          <div>{d.customerName}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>{d.customerPhone} · TVBH: {d.advisorName}</div>
                        </td>
                        <td>
                          <div style={{ fontFamily: 'ui-monospace, monospace', fontSize: 12, fontWeight: 600 }}>{d.vin}</div>
                          <div>{d.modelName}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>TK Escrow: {d.escrowAccountNo}</div>
                        </td>
                        <td>
                          <div style={{ fontWeight: 700 }}>{d.bankName}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>LTV {d.ltvPct}% · Giá xe {fmtCompactVnd(d.vehiclePriceVnd)}</div>
                          {d.guaranteeLetterNo && (
                            <div className="muted" style={{ fontSize: 11 }}>BL: {d.guaranteeLetterNo}</div>
                          )}
                        </td>
                        <td className="right tabular-nums">
                          <div style={{ fontWeight: 700, color: '#0f172a' }}>{fmtMoney(d.loanAmountVnd)}</div>
                          <div style={{ fontSize: 11.5, color: '#15803d', fontWeight: 600 }}>
                            HH F&amp;I: +{fmtMoney(d.fiCommissionVnd)}
                          </div>
                        </td>
                        <td>
                          <div style={{ fontWeight: 600, fontSize: 12.5 }}>{d.cavetAppointmentStatus}</div>
                          <div style={{ marginTop: 3 }}>
                            <Badge
                              text={d.insuranceLinked ? `Đã gắn BH (${d.insuranceProvider})` : `Chưa gắn BH (${d.insuranceProvider})`}
                              css={d.insuranceLinked ? 'success' : 'warning'}
                            />
                          </div>
                        </td>
                        <td>
                          <div style={{ marginBottom: 4 }}>
                            <Badge text={d.escrowStatusLabel} css={stMeta.badge} />
                          </div>
                          <div style={{ display: 'flex', gap: 3, flexWrap: 'wrap' }}>
                            {ESCROW_STEPS.map((st, idx) => {
                              const passed = idx <= d.stepIndex
                              return (
                                <span
                                  key={st.code}
                                  style={{
                                    fontSize: 10.5,
                                    padding: '2px 6px',
                                    borderRadius: 999,
                                    fontWeight: passed ? 700 : 500,
                                    background: passed ? (isDone ? '#dcfce7' : '#e0f2fe') : '#f1f5f9',
                                    color: passed ? (isDone ? '#166534' : '#0369a1') : '#94a3b8'
                                  }}
                                >
                                  {idx + 1}. {st.short}
                                </span>
                              )
                            })}
                          </div>
                          <div className="muted" style={{ fontSize: 11, marginTop: 3 }}>
                            Cập nhật: {d.updatedBy} · {fmtDateTime(d.updatedAtUtc)}
                          </div>
                        </td>
                        <td className="right">
                          <div style={{ display: 'flex', flexDirection: 'column', gap: 5, alignItems: 'flex-end' }}>
                            {d.canAdvance ? (
                              <button
                                type="button"
                                className="btn xs"
                                disabled={advancingId === d.id}
                                onClick={() => handleAdvanceEscrow(d)}
                              >
                                {advancingId === d.id ? 'Đang chuyển...' : `→ ${d.nextStatusLabel}`}
                              </button>
                            ) : (
                              <Badge text="Hoàn tất giải ngân" css="success" />
                            )}
                            <button
                              type="button"
                              className="btn xs ghost"
                              onClick={() => handleOpenAudit(d)}
                            >
                              Lịch sử Diff ({d.auditCount || 1})
                            </button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}

          <VinaFloatingBulkBar
            selectedCount={selectedIds.length}
            totalCount={undisbursedEscrows.length}
            unitLabel="hồ sơ vay 3 bên"
            onSelectAll={() => setSelectedIds(undisbursedEscrows.map(d => d.id))}
            onClearSelection={() => setSelectedIds([])}
            actions={[
              {
                key: 'batch-disburse',
                label: 'Giải ngân Escrow hàng loạt',
                variant: 'primary',
                loading: batchBusy,
                loadingLabel: 'Đang giải ngân...',
                onClick: handleBatchDisburse
              }
            ]}
          />
        </section>
      )}

      {/* ═══════════════════════ REAL-TIME MARGIN SIMULATOR MODAL ═══════════════════════ */}
      {simUnit && (
        <Modal
          title={`Thác nước Lãi/Lỗ & Mô phỏng Giảm giá · ${simUnit.vin}`}
          wide={true}
          onClose={() => setSimUnit(null)}
        >
          <div style={{ marginBottom: 12, display: 'flex', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap' }}>
            <div>
              <strong>{simUnit.modelName}</strong> ({simUnit.trim} · {simUnit.exteriorColor})
              <div className="muted" style={{ fontSize: 12 }}>
                {simUnit.branchName} · TVBH: {simUnit.advisorName} · Tồn kho {simUnit.floorplanDaysInStock} ngày (Ân hạn {simUnit.floorplanGraceDays} ngày)
              </div>
            </div>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn xs ghost"
                onClick={() => {
                  const d = 10_000_000
                  const a = 5_000_000
                  setSimDiscount(d); setSimFreeAcc(a); setSimExtraDays(0)
                  runSimulation(simUnit, d, a, 0, simSellingPrice)
                }}
              >
                Kịch bản an toàn
              </button>
              <button
                type="button"
                className="btn xs danger"
                onClick={() => {
                  const d = 85_000_000
                  const a = 25_000_000
                  setSimDiscount(d); setSimFreeAcc(a); setSimExtraDays(15)
                  runSimulation(simUnit, d, a, 15, simSellingPrice)
                }}
              >
                Thử giảm sâu (Chặn bán lỗ)
              </button>
            </div>
          </div>

          <div className="grid-2" style={{ marginBottom: 12 }}>
            <div>
              <label>Giá bán thỏa thuận (VNĐ)</label>
              <input
                type="number"
                step="1000000"
                value={simSellingPrice}
                onChange={e => setSimSellingPrice(Number(e.target.value) || 0)}
              />
            </div>
            <div>
              <label>Giảm giá tiền mặt đề xuất (VNĐ)</label>
              <input
                type="number"
                step="1000000"
                min="0"
                value={simDiscount}
                onChange={e => setSimDiscount(Number(e.target.value) || 0)}
              />
            </div>
            <div>
              <label>Phụ kiện tặng kèm miễn phí (VNĐ)</label>
              <input
                type="number"
                step="1000000"
                min="0"
                value={simFreeAcc}
                onChange={e => setSimFreeAcc(Number(e.target.value) || 0)}
              />
            </div>
            <div>
              <label>Số ngày tồn kho Floorplan dự kiến thêm</label>
              <input
                type="number"
                min="0"
                max="180"
                value={simExtraDays}
                onChange={e => setSimExtraDays(Number(e.target.value) || 0)}
              />
            </div>
          </div>

          <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 12 }}>
            <button
              type="button"
              className="btn sm"
              disabled={simBusy}
              onClick={() => runSimulation(simUnit, simDiscount, simFreeAcc, simExtraDays, simSellingPrice)}
            >
              {simBusy ? 'Đang tính toán...' : 'Chạy mô phỏng Lãi/Lỗ Real-time'}
            </button>
          </div>

          {simErr && <Flash msg={{ ok: false, text: simErr }} />}

          {simResult && (
            <div>
              <div
                role="alert"
                style={{
                  padding: '11px 14px',
                  borderRadius: 10,
                  marginBottom: 12,
                  border: `1px solid ${simResult.blockedByMarginFloor ? '#fca5a5' : '#86efac'}`,
                  background: simResult.blockedByMarginFloor ? '#fef2f2' : '#f0fdf4',
                  color: simResult.blockedByMarginFloor ? '#991b1b' : '#166534'
                }}
              >
                <div style={{ fontWeight: 700, fontSize: 13.5 }}>
                  {simResult.blockedByMarginFloor ? '⛔ CHẶN DUYỆT BÁN LỖ · ' : '✅ ĐẠT NGƯỠNG LỢI NHUẬN · '}
                  {simResult.approvalLevelRequired}
                </div>
                <div style={{ fontSize: 12.5, marginTop: 3 }}>{simResult.warningMessage}</div>
              </div>

              <div className="grid-3" style={{ marginBottom: 14 }}>
                <div className="kpi">
                  <div className="l">Lãi ròng hiện tại</div>
                  <div className="v tabular-nums" style={{ fontSize: 17, color: simResult.before.netUnitProfitVnd < 0 ? '#dc2626' : '#0f172a' }}>
                    {fmtSignedMoney(simResult.before.netUnitProfitVnd)}
                  </div>
                  <div className="muted" style={{ fontSize: 11.5 }}>Biên {simResult.before.netMarginPct}%</div>
                </div>
                <div className="kpi">
                  <div className="l">Lãi ròng sau mô phỏng</div>
                  <div className="v tabular-nums" style={{ fontSize: 17, color: simResult.simulated.netUnitProfitVnd < 0 ? '#dc2626' : '#15803d' }}>
                    {fmtSignedMoney(simResult.simulated.netUnitProfitVnd)}
                  </div>
                  <div className="muted" style={{ fontSize: 11.5 }}>
                    Biên {simResult.simulated.netMarginPct}% (Sàn {simResult.minMarginFloorPct}%)
                  </div>
                </div>
                <div className="kpi">
                  <div className="l">Chênh lệch lãi ròng</div>
                  <div className="v tabular-nums" style={{ fontSize: 17, color: simResult.deltaProfitVnd < 0 ? '#dc2626' : '#15803d' }}>
                    {fmtSignedMoney(simResult.deltaProfitVnd)}
                  </div>
                  <div className="muted" style={{ fontSize: 11.5 }}>
                    Lãi Floorplan mới: {fmtMoney(simResult.simulated.floorplanInterestVnd)}
                  </div>
                </div>
              </div>

              <div className="card" style={{ marginBottom: 0 }}>
                <h3 style={{ marginBottom: 10 }}>Cấu trúc Thác nước Lãi/Lỗ (Unit P&amp;L Waterfall)</h3>
                <div style={{ display: 'flex', flexDirection: 'column', gap: 7 }}>
                  {(simResult.waterfallSteps || []).map(step => {
                    const pct = Math.max(4, Math.min(100, Math.round(Math.abs(step.amountVnd) / maxWaterfallAbs * 100)))
                    const barColor =
                      step.type === 'loss' ? '#dc2626'
                        : step.type === 'profit' ? '#16a34a'
                          : step.type === 'cost' ? '#f97316'
                            : step.type === 'income' ? '#0d9488'
                              : '#2563eb'
                    const isBold = step.type === 'base' || step.type === 'subtotal' || step.type === 'profit' || step.type === 'loss'
                    return (
                      <div
                        key={step.key}
                        style={{
                          display: 'grid',
                          gridTemplateColumns: 'minmax(150px, 240px) minmax(0, 1fr) minmax(115px, 145px)',
                          gap: 10,
                          alignItems: 'center',
                          paddingTop: isBold ? 4 : 0,
                          borderTop: step.type === 'profit' || step.type === 'loss' ? '1px dashed var(--line)' : 'none'
                        }}
                      >
                        <div style={{ fontSize: 12.5, fontWeight: isBold ? 700 : 500 }}>{step.label}</div>
                        <div style={{ height: 12, background: '#f1f5f9', borderRadius: 999, overflow: 'hidden' }}>
                          <div style={{ width: `${pct}%`, height: '100%', background: barColor, borderRadius: 999 }} />
                        </div>
                        <div
                          className="right tabular-nums"
                          style={{
                            fontSize: 12.5,
                            fontWeight: isBold ? 700 : 600,
                            color: step.amountVnd < 0 ? '#dc2626' : (step.type === 'income' || step.type === 'profit' ? '#15803d' : '#0f172a')
                          }}
                        >
                          {fmtSignedMoney(step.amountVnd)}
                        </div>
                      </div>
                    )
                  })}
                </div>
              </div>
            </div>
          )}
        </Modal>
      )}

      {/* ═══════════════════════ AUDIT DIFF DRAWER ═══════════════════════ */}
      <VinaAuditDiffDrawer
        open={auditDrawer.open}
        onClose={() => setAuditDrawer(prev => ({ ...prev, open: false }))}
        title={auditDrawer.title}
        subtitle={auditDrawer.subtitle}
        entries={auditDrawer.entries}
        fieldLabels={ESCROW_FIELD_LABELS}
        initialChangedOnly={false}
      />
    </div>
  )
}
