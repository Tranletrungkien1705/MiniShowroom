// Advisor simulation only. Explicit values, no hidden defaults or current-law/rate claim.
export const calculatorTerms = Object.freeze([12,24,36,48,60,72,84,96]);
export const calculatorFuels = Object.freeze(['Xăng','Dầu','Hybrid','Điện']);
export const calculatorCustomSegments = Object.freeze(['Passenger','Pickup','Van']);
export const maxCalculatorVnd = 9000000000000;
const text = x => typeof x === 'string' && x.trim() !== '' && x === x.trim();
const positiveInt = x => Number.isSafeInteger(x) && x > 0;
const money = v => typeof v === 'string' && /^[0-9]+$/.test(v) && Number.isSafeInteger(Number(v)) && Number(v)<=maxCalculatorVnd ? Number(v) : null;
const number = (v,min,max) => typeof v === 'string' && /^[0-9]+(?:\.[0-9]+)?$/.test(v) && Number.isFinite(Number(v)) && Number(v)>=min && Number(v)<=max ? Number(v):null;
const asMoney = v => Number.isSafeInteger(v) && v > 0 && v<=maxCalculatorVnd ? String(v):'';
const unique = (values,key) => new Set(values.map(x=>x[key])).size===values.length;
export function calculatorPresets(raw) {
  if (!raw || !Array.isArray(raw.models) || !Array.isArray(raw.provinces) || !Array.isArray(raw.banks)) return null;
  if (!raw.models.every(m=>m && positiveInt(m.id) && text(m.name)) || !unique(raw.models,'id') ||
      !raw.provinces.every(p=>p && text(p.code) && text(p.name)) || !unique(raw.provinces,'code') ||
      !raw.banks.every(b=>b && text(b.code) && text(b.name)) || !unique(raw.banks,'code')) return null;
  return {models:raw.models.map(m=>({id:m.id,name:m.name,listPrice:m.listPrice,fuelType:m.fuelType,segment:m.segment,seats:m.seats})),
    provinces:raw.provinces.map(p=>({code:p.code,name:p.name,feeZone:p.feeZone})),
    banks:raw.banks.map(b=>({code:b.code,name:b.name,defaultAnnualRate:b.defaultAnnualRate}))};
}
export function blankCalculatorForm() {
  return {modelId:'',listPrice:'',discount:'',accessoriesAmount:'',provinceCode:'',fuelType:'',segment:'',seats:'',
    ownerType:'',insuranceMode:'',downPaymentMode:'',downPaymentPercent:'',downPaymentAmount:'',bankCode:'',annualInterestRate:'',termMonths:''};
}
export function chooseCalculatorModel(form,presets,id) {
  const m=presets?.models.find(x=>String(x.id)===id);
  return {...form,modelId:id==='custom'?'custom':m?String(m.id):'',listPrice:m?asMoney(m.listPrice):'',
    fuelType:m&&text(m.fuelType)?m.fuelType:'',segment:m&&text(m.segment)?m.segment:'',
    seats:m&&positiveInt(m.seats)&&m.seats<=100?String(m.seats):''};
}
export function chooseCalculatorBank(form,presets,code) {
  const b=presets?.banks.find(x=>x.code===code);
  return {...form,bankCode:b?b.code:'',annualInterestRate:b&&typeof b.defaultAnnualRate==='number'&&Number.isFinite(b.defaultAnnualRate)&&b.defaultAnnualRate>=0&&b.defaultAnnualRate<=35?String(b.defaultAnnualRate):''};
}
export function calculatorRequest(form,presets) {
  if (!form || !presets) return null;
  const custom=form.modelId==='custom',model=presets.models.find(x=>String(x.id)===form.modelId);
  if (!custom&&!model) return null;
  if (!text(form.fuelType)||!text(form.segment)) return null;
  const seats=number(form.seats,1,100);
  if (!positiveInt(seats)) return null;
  if (custom ? !calculatorFuels.includes(form.fuelType)||!calculatorCustomSegments.includes(form.segment) :
      model.fuelType!==form.fuelType||model.segment!==form.segment||model.seats!==seats) return null;
  const listPrice=money(form.listPrice),discount=money(form.discount),accessoriesAmount=money(form.accessoriesAmount);
  if (listPrice===null||listPrice<=0||discount===null||discount>listPrice||accessoriesAmount===null) return null;
  if (!presets.provinces.some(p=>p.code===form.provinceCode)||!presets.banks.some(b=>b.code===form.bankCode)) return null;
  if (!['personal','corporate'].includes(form.ownerType)||!['include','exclude'].includes(form.insuranceMode)) return null;
  if (!['percent','vnd'].includes(form.downPaymentMode)) return null;
  const downPaymentPercent=form.downPaymentMode==='percent'?number(form.downPaymentPercent,0,100):0;
  const downPaymentAmount=form.downPaymentMode==='vnd'?money(form.downPaymentAmount):0;
  if (downPaymentPercent===null||downPaymentAmount===null||downPaymentAmount>listPrice-discount) return null;
  const annualInterestRate=number(form.annualInterestRate,0,35),termMonths=number(form.termMonths,12,96);
  if (annualInterestRate===null||!calculatorTerms.includes(termMonths)) return null;
  return {mode:custom?'custom':'model',modelId:custom?null:model.id,listPrice,discount,accessoriesAmount,
    provinceCode:form.provinceCode,fuelType:form.fuelType,segment:form.segment,seats,
    isCorporate:form.ownerType==='corporate',includePhysicalInsurance:form.insuranceMode==='include',
    downPaymentMode:form.downPaymentMode,downPaymentPercent,downPaymentAmount,bankCode:form.bankCode,annualInterestRate,termMonths};
}
export function calculatorKey(req) { return req?JSON.stringify(req):null; }
const n=x=>typeof x==='number'&&Number.isFinite(x)&&x>=0;
export function acceptedCalculatorResult(req,envelope,presets) {
  if (!req||!envelope||!envelope.input||!envelope.result) return null;
  const input=envelope.input;
  if (Object.keys(input).length!==Object.keys(req).length||!Object.keys(req).every(k=>Object.hasOwn(input,k)&&input[k]===req[k])) return null;
  const r=envelope.result,roll=r.rolling,province=presets?.provinces.find(p=>p.code===req.provinceCode),bank=presets?.banks.find(b=>b.code===req.bankCode);
  if(!province||!bank||roll?.provinceName!==province.name||r.bankName!==bank.name||(text(province.feeZone)&&roll.feeZone!==province.feeZone))return null;
  if (!roll || roll.listPrice!==req.listPrice||roll.discount!==req.discount||roll.accessoriesAmount!==req.accessoriesAmount||
      roll.provinceCode!==req.provinceCode||r.bankCode!==req.bankCode||r.annualInterestRate!==req.annualInterestRate||r.termMonths!==req.termMonths||
      (req.downPaymentMode==='percent'?r.downPaymentPercent!==req.downPaymentPercent:r.downPaymentAmount!==req.downPaymentAmount)) return null;
  const rollingFields=['listPrice','discount','finalPrice','extractedVat','taxBasePrice','registrationRate','registrationFee','plateFee','inspectionFee','roadFee','tndsFee','physicalInsuranceFee','accessoriesAmount','totalRollingPayable'];
  const resultFields=['downPaymentPercent','downPaymentAmount','loanAmount','initialCashRequired','annualInterestRate','monthlyAnnuityPayment','firstMonthReducingPayment','lastMonthReducingPayment','totalInterestAnnuity','totalInterestReducing'];
  if (!rollingFields.every(k=>n(roll[k]))||!resultFields.every(k=>n(r[k]))||!text(roll.provinceName)||!text(r.bankName)||typeof roll.isElectricBev!=='boolean')return null;
  const schedule=rows=>Array.isArray(rows)&&rows.length===req.termMonths&&rows.every((row,i)=>row&&row.month===i+1&&['openingBalance','principalPayment','interestPayment','totalPayment','closingBalance'].every(k=>n(row[k])));
  return schedule(r.reducingSchedule)&&schedule(r.annuitySchedule)?r:null;
}
export function calculatorOwner() { let e=0;return {invalidate(){e++},begin(){return ++e},isCurrent(t){return t===e}}; }
