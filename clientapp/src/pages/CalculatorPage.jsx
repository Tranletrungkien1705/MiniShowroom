import React, { useEffect, useRef, useState } from 'react'
import { api, fmtMoney, getClientApiKey } from '../api'
import { Badge, Flash } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'
import { calculatorTerms, calculatorFuels, calculatorCustomSegments, maxCalculatorVnd, calculatorPresets, blankCalculatorForm, chooseCalculatorModel, chooseCalculatorBank, calculatorRequest, calculatorKey, acceptedCalculatorResult, calculatorOwner } from './calculatorIntent.mjs'

const readOpts = { cache:'no-store', _vcRefreshRetried:true, redirect:'error' }
const scopeKey = () => { try { const actual=getClientApiKey(), stored=localStorage.getItem('minishowroom_api_key')||''; return actual===stored?actual:null } catch { return null } }
function CalcField({id,label,children}) { return <div style={{flex:1,minWidth:0}}><label htmlFor={id}>{label}</label>{children}</div> }

export default function CalculatorPage({ orgVersion, notify }) {
  const [presets, setPresets] = useState(null)
  const [loadState, setLoadState] = useState('loading')
  const [reload, setReload] = useState(0)
  const [form, setForm] = useState(blankCalculatorForm)
  const [published, setPublished] = useState(null)
  const [tab, setTab] = useState('reducing')
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)
  const presetsOwner=useRef(calculatorOwner()), resultOwner=useRef(calculatorOwner())
  const presetsKey=useRef(null), resultScopeKey=useRef(null), liveOrg=useRef(orgVersion)
  liveOrg.current=orgVersion
  const clearResult=()=>{resultOwner.current.invalidate();resultScopeKey.current=null;setPublished(null);setErr('');setBusy(false)}
  const invalidateScope=()=>{presetsOwner.current.invalidate();presetsKey.current=null;clearResult();setPresets(null);setForm(blankCalculatorForm());setLoadState('loading');setReload(n=>n+1)}

  useEffect(()=>{
    const owner=presetsOwner.current,ticket=owner.begin(),key=scopeKey(),org=orgVersion;
    clearResult();presetsKey.current=null;setPresets(null);setForm(blankCalculatorForm());setLoadState('loading');
    if(key===null){setLoadState('scope');return ()=>owner.invalidate()}
    api.calculatorPresets(readOpts).then(r=>{
      if(!owner.isCurrent(ticket)||liveOrg.current!==org||scopeKey()!==key)return;
      const data=calculatorPresets(r.data);if(!data)throw new Error('invalid presets');
      presetsKey.current=key;setPresets({...data,org});setLoadState('ready');
    }).catch(()=>{if(owner.isCurrent(ticket)){setLoadState('error');setPresets(null)}});
    return ()=>{owner.invalidate();resultOwner.current.invalidate()};
  },[orgVersion,reload])
  useEffect(()=>{
    const onStorage=e=>{if(e.key==='minishowroom_api_key'||e.key===null)invalidateScope()};
    const onFocus=()=>{if(presetsKey.current!==null&&scopeKey()!==presetsKey.current)invalidateScope()};
    const onHide=()=>clearResult();
    const onVisibility=()=>{if(document.visibilityState==='hidden')clearResult();else onFocus()};
    window.addEventListener('storage',onStorage);window.addEventListener('focus',onFocus);window.addEventListener('pagehide',onHide);document.addEventListener('visibilitychange',onVisibility);
    return ()=>{window.removeEventListener('storage',onStorage);window.removeEventListener('focus',onFocus);window.removeEventListener('pagehide',onHide);document.removeEventListener('visibilitychange',onVisibility);presetsOwner.current.invalidate();resultOwner.current.invalidate()}
  },[])

  const currentPresets=presets?.org===orgVersion&&presetsKey.current!==null&&presetsKey.current===scopeKey()?presets:null;
  const request=calculatorRequest(form,currentPresets), key=calculatorKey(request);
  const accepted=published&&key&&published.key===key&&published.org===orgVersion&&currentPresets&&resultScopeKey.current===scopeKey()?published:null;
  const sim=accepted?.sim||null;
  const edit=(k,v)=>{clearResult();setForm(f=>({...f,[k]:v}))};
  const onModelChange=id=>{clearResult();setForm(f=>chooseCalculatorModel(f,currentPresets,id))};
  const onBankChange=code=>{clearResult();setForm(f=>chooseCalculatorBank(f,currentPresets,code))};
  const runSim=async()=>{
    const payload=calculatorRequest(form,currentPresets), capturedKey=scopeKey(),org=orgVersion;
    if(!payload||capturedKey===null||capturedKey!==presetsKey.current||busy)return;
    const owner=resultOwner.current,ticket=owner.begin();setBusy(true);setErr('');setPublished(null);
    try{const res=await api.simulateLoanStrict(payload);
      if(!owner.isCurrent(ticket)||liveOrg.current!==org||scopeKey()!==capturedKey||presetsKey.current!==capturedKey)return;
      const simulation=acceptedCalculatorResult(payload,res.data,currentPresets);if(!simulation)throw new Error('unverified simulation');
      resultScopeKey.current=capturedKey;setPublished({sim:simulation,key:calculatorKey(payload),org,request:payload});setTab('reducing');
    }catch{if(owner.isCurrent(ticket)){setErr('Chưa xác minh được kết quả mô phỏng theo đầu vào hiện tại. Kiểm tra danh mục và tính lại.');setPublished(null)}}
    finally{if(owner.isCurrent(ticket))setBusy(false)}
  };

  // Preserve the legacy factory hook surface without activating an unverified export. Native file handlers recalculate independently.
  const exportHeld=()=>notify?.(false,'Chưa kiểm chứng tệp xuất cùng kết quả đang xem.');
  useVinaPageExport(()=>({title:'Mô phỏng chi phí và trả góp',onExportExcel:accepted?exportHeld:null,onExportPdf:accepted?exportHeld:null}),[accepted]);

  if(!currentPresets)return <div className="card calculator-status"><p role="status">{loadState==='loading'?'Đang tải danh mục…':loadState==='scope'?'Phạm vi danh mục đã thay đổi. Làm mới trang để xác minh tổ chức.':'Chưa tải được danh mục mẫu xe, khu vực hoặc ngân hàng.'}</p>{loadState!=='loading'&&<button className="btn ghost" type="button" onClick={()=>setReload(n=>n+1)}>Thử lại</button>}</div>;
  const activeRows=sim?(tab==='reducing'?sim.reducingSchedule:sim.annuitySchedule):[];
  const custom=form.modelId==='custom',hasModel=!!form.modelId&&!custom;
  const numStyle={minHeight:44};
  return (
    <div className="advisor-calculator">
      <div className="toolbar"><h1 style={{margin:0}}>Mô phỏng chi phí lăn bánh và trả góp</h1><div className="sp"/></div>
      <p className="muted">Công cụ tư vấn theo cấu hình hệ thống, không phải báo giá, xác nhận thuế/phí hiện hành hay đề nghị tín dụng. Chọn rõ từng đầu vào rồi tính.</p>
      {err&&<Flash msg={{ok:false,text:err}}/>}
      <div className="grid-2">
        <div className="card">
          <h2>1. Thông số xe và phương án vay</h2>
          <div className="row">
            <CalcField id="calc-model" label="Mẫu xe *"><select id="calc-model" style={numStyle} value={form.modelId} onChange={e=>onModelChange(e.target.value)}><option value="">Chọn mẫu xe hoặc nhập tùy chỉnh</option><option value="custom">Xe tùy chỉnh</option>{currentPresets.models.map(m=><option key={m.id} value={String(m.id)}>{m.name}{Number.isFinite(m.listPrice)&&m.listPrice>0?' · '+fmtMoney(m.listPrice):' · chưa có giá'}</option>)}</select></CalcField>
            <CalcField id="calc-province" label="Khu vực đăng ký (theo danh mục) *"><select id="calc-province" style={numStyle} value={form.provinceCode} onChange={e=>edit('provinceCode',e.target.value)}><option value="">Chọn khu vực</option>{currentPresets.provinces.map(p=><option key={p.code} value={p.code}>{p.name}{p.feeZone?' · '+p.feeZone:''}</option>)}</select></CalcField>
          </div>
          <div className="row">
            <CalcField id="calc-price" label="Giá xe mô phỏng (VNĐ nguyên) *"><input id="calc-price" style={numStyle} type="number" min={1} max={maxCalculatorVnd} step={1} value={form.listPrice} onChange={e=>edit('listPrice',e.target.value)}/></CalcField>
            <CalcField id="calc-discount" label="Chiết khấu (0 nếu không) *"><input id="calc-discount" style={numStyle} type="number" min={0} step={1} value={form.discount} onChange={e=>edit('discount',e.target.value)}/></CalcField>
            <CalcField id="calc-accessories" label="Phụ kiện (0 nếu không) *"><input id="calc-accessories" style={numStyle} type="number" min={0} step={1} value={form.accessoriesAmount} onChange={e=>edit('accessoriesAmount',e.target.value)}/></CalcField>
          </div>
          <div className="row">
            <CalcField id="calc-fuel" label="Nhiên liệu *">{custom?<select id="calc-fuel" style={numStyle} value={form.fuelType} onChange={e=>edit('fuelType',e.target.value)}><option value="">Chọn nhiên liệu</option>{calculatorFuels.map(x=><option key={x}>{x}</option>)}</select>:<input id="calc-fuel" style={numStyle} readOnly value={form.fuelType} placeholder="Theo mẫu xe đã chọn"/>}</CalcField>
            <CalcField id="calc-segment" label="Phân nhóm xe *">{custom?<select id="calc-segment" style={numStyle} value={form.segment} onChange={e=>edit('segment',e.target.value)}><option value="">Chọn phân nhóm</option>{calculatorCustomSegments.map(x=><option key={x} value={x}>{x==='Passenger'?'Xe con (không pickup/van)':x}</option>)}</select>:<input id="calc-segment" style={numStyle} readOnly value={form.segment} placeholder="Theo mẫu xe đã chọn"/>}</CalcField>
            <CalcField id="calc-seats" label="Số chỗ ngồi *"><input id="calc-seats" style={numStyle} type="number" min={1} max={100} step={1} readOnly={!custom} value={form.seats} onChange={e=>edit('seats',e.target.value)}/></CalcField>
          </div>
          {hasModel&&(!form.fuelType||!form.segment||!form.seats)&&<p role="status" className="muted">Mẫu xe chưa có đủ thông số cấu hình. Chọn mẫu khác hoặc nhập xe tùy chỉnh rõ ràng.</p>}
          <div className="row">
            <CalcField id="calc-owner" label="Loại đăng ký *"><select id="calc-owner" style={numStyle} value={form.ownerType} onChange={e=>edit('ownerType',e.target.value)}><option value="">Chọn loại đăng ký</option><option value="personal">Cá nhân</option><option value="corporate">Doanh nghiệp</option></select></CalcField>
            <CalcField id="calc-insurance" label="Bảo hiểm vật chất trong mô phỏng *"><select id="calc-insurance" style={numStyle} value={form.insuranceMode} onChange={e=>edit('insuranceMode',e.target.value)}><option value="">Chọn phương án</option><option value="include">Có (theo cấu hình)</option><option value="exclude">Không</option></select></CalcField>
          </div>
          <div className="row">
            <CalcField id="calc-bank" label="Cấu hình ngân hàng *"><select id="calc-bank" style={numStyle} value={form.bankCode} onChange={e=>onBankChange(e.target.value)}><option value="">Chọn cấu hình</option>{currentPresets.banks.map(b=><option key={b.code} value={b.code}>{b.name}{Number.isFinite(b.defaultAnnualRate)?' · cấu hình '+b.defaultAnnualRate+'%/năm':''}</option>)}</select></CalcField>
            <CalcField id="calc-rate" label="Lãi suất nhập/cấu hình (%/năm) *"><input id="calc-rate" style={numStyle} type="number" min={0} max={35} step="0.01" value={form.annualInterestRate} onChange={e=>edit('annualInterestRate',e.target.value)}/></CalcField>
            <CalcField id="calc-term" label="Kỳ hạn mô phỏng *"><select id="calc-term" style={numStyle} value={form.termMonths} onChange={e=>edit('termMonths',e.target.value)}><option value="">Chọn số tháng</option>{calculatorTerms.map(m=><option key={m} value={m}>{m} tháng</option>)}</select></CalcField>
          </div>
          <div className="row">
            <CalcField id="calc-down-mode" label="Kiểu trả trước *"><select id="calc-down-mode" style={numStyle} value={form.downPaymentMode} onChange={e=>edit('downPaymentMode',e.target.value)}><option value="">Chọn cách nhập</option><option value="percent">Theo % giá xe</option><option value="vnd">Theo số tiền VNĐ</option></select></CalcField>
            {form.downPaymentMode==='percent'&&<CalcField id="calc-down-percent" label="Trả trước (%) *"><input id="calc-down-percent" style={numStyle} type="number" min={0} max={100} step="0.01" value={form.downPaymentPercent} onChange={e=>edit('downPaymentPercent',e.target.value)}/></CalcField>}
            {form.downPaymentMode==='vnd'&&<CalcField id="calc-down-amount" label="Trả trước (VNĐ) *"><input id="calc-down-amount" style={numStyle} type="number" min={0} step={1} value={form.downPaymentAmount} onChange={e=>edit('downPaymentAmount',e.target.value)}/></CalcField>}
          </div>
          <p className="muted" role="status">{busy?'Đang tính theo đầu vào đã chọn…':request?'Đầu vào đầy đủ. Bấm tính để xem mô phỏng mới.':'Điền đầy đủ giá/số tiền, khu vực, mẫu xe, ngân hàng và phương án vay hợp lệ.'}</p>
          <button className="btn calculator-run" style={{minHeight:44,minWidth:44}} type="button" disabled={busy||!request} onClick={runSim}>{busy?'Đang tính…':'Tính mô phỏng'}</button>
        </div>
        {!sim&&<div className="card calculator-empty" role="status"><h2>2. Kết quả mô phỏng</h2><p className="muted">Chưa có kết quả cho đầu vào hiện tại. Thay đổi thông số sẽ xóa kết quả cũ để tránh nhầm lẫn.</p></div>}
        {sim && (
          <div className="card">
            <div className="row" style={{ marginBottom: 8 }}>
              <h2 style={{ margin: 0, flex: 1 }}>2. Kết quả mô phỏng chi phí và vay</h2>
              {sim.rolling.isElectricBev && <Badge text="BEV theo cấu hình mô phỏng" css="success" />}
            </div>
            <dl className="dl">
              <dt>Giá xe sau CK (đã gồm VAT)</dt>
              <dd>{fmtMoney(sim.rolling.finalPrice)} <span className="muted">(VAT tách theo cấu hình: {fmtMoney(sim.rolling.extractedVat)})</span></dd>
              <dt>Lệ phí trước bạ ({Math.round(sim.rolling.registrationRate * 1000) / 10}%)</dt>
              <dd>{fmtMoney(sim.rolling.registrationFee)} <span className="muted">({sim.rolling.provinceName})</span></dd>
              <dt>Phí biển số ({sim.rolling.feeZone})</dt>
              <dd>{fmtMoney(sim.rolling.plateFee)}</dd>
              <dt>Đăng kiểm + Đường bộ + TNDS</dt>
              <dd>{fmtMoney(sim.rolling.inspectionFee + sim.rolling.roadFee + sim.rolling.tndsFee)}</dd>
              <dt>BH vật chất + Phụ kiện</dt>
              <dd>{fmtMoney(sim.rolling.physicalInsuranceFee + sim.rolling.accessoriesAmount)}</dd>
              <dt style={{ fontWeight: 700 }}>TỔNG CHI PHÍ MÔ PHỎNG</dt>
              <dd style={{ fontWeight: 700, color: 'var(--brand)', fontSize: 16 }}>{fmtMoney(sim.rolling.totalRollingPayable)}</dd>
              <dt>Trả trước tiền xe ({sim.downPaymentPercent}%)</dt>
              <dd>{fmtMoney(sim.downPaymentAmount)}</dd>
              <dt>Số tiền vay ngân hàng</dt>
              <dd><strong>{fmtMoney(sim.loanAmount)}</strong> ({sim.bankName})</dd>
              <dt style={{ fontWeight: 700 }}>Tổng tiền chuẩn bị ban đầu</dt>
              <dd style={{ fontWeight: 700, color: 'var(--warning)' }}>{fmtMoney(sim.initialCashRequired)} <span className="muted">(Trả trước + toàn bộ phí ĐK)</span></dd>
              <dt>Tháng đầu (Dư nợ giảm dần)</dt>
              <dd><strong>{fmtMoney(sim.firstMonthReducingPayment)}</strong> · Tổng lãi: {fmtMoney(sim.totalInterestReducing)}</dd>
              <dt>Trả đều hàng tháng (Annuity)</dt>
              <dd><strong>{fmtMoney(sim.monthlyAnnuityPayment)}</strong> · Tổng lãi: {fmtMoney(sim.totalInterestAnnuity)}</dd>
            </dl>
            <div className="muted" style={{ fontSize: 12, marginTop: 8 }}>Ghi chú cấu hình máy tính (chưa xác minh hiệu lực pháp lý): {sim.rolling.legalNote}</div>
            <p className="muted">Chưa kiểm chứng đối chiếu tệp xuất và kết quả này. Xuất native sẽ tính lại, không dùng như báo giá xác nhận.</p>
          </div>
        )}
      </div>

      {sim && (
        <div className="card">
          <div className="toolbar" style={{ marginBottom: 10 }}>
            <h2 style={{ margin: 0 }}>3. Bảng Lịch trả nợ Chi tiết ({sim.termMonths} kỳ)</h2>
            <div className="sp" />
            <button className={`btn sm ${tab === 'reducing' ? '' : 'gray'}`} onClick={() => setTab('reducing')}>
              Dư nợ giảm dần ({fmtMoney(sim.firstMonthReducingPayment)} → {fmtMoney(sim.lastMonthReducingPayment)})
            </button>
            <button className={`btn sm ${tab === 'annuity' ? '' : 'gray'}`} onClick={() => setTab('annuity')}>
              Trả đều hàng tháng / Annuity ({fmtMoney(sim.monthlyAnnuityPayment)}/tháng)
            </button>
          </div>
          <div className="table-wrap" style={{ maxHeight: 420, overflowY: 'auto' }}>
            <table>
              <thead>
                <tr>
                  <th>Kỳ</th>
                  <th className="right">Dư nợ đầu kỳ</th>
                  <th className="right">Trả gốc</th>
                  <th className="right">Trả lãi</th>
                  <th className="right">Tổng trả hàng tháng</th>
                  <th className="right">Dư nợ cuối kỳ</th>
                </tr>
              </thead>
              <tbody>
                {activeRows.map(r => (
                  <tr key={r.month}>
                    <td><strong>Tháng {r.month}</strong></td>
                    <td className="right">{fmtMoney(r.openingBalance)}</td>
                    <td className="right">{fmtMoney(r.principalPayment)}</td>
                    <td className="right">{fmtMoney(r.interestPayment)}</td>
                    <td className="right"><strong>{fmtMoney(r.totalPayment)}</strong></td>
                    <td className="right">{fmtMoney(r.closingBalance)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  )
}
