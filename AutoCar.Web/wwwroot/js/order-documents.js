'use strict';
(()=>{
 const esc=AC.esc;
 const day=value=>value?new Date(value).toLocaleDateString('vi-VN',{timeZone:'Asia/Ho_Chi_Minh'}):'Chưa thỏa thuận';
 const inputDay=value=>value?new Date(new Date(value).getTime()+7*3600000).toISOString().slice(0,10):'';
 const states={Pending:'Chờ xác nhận',Confirmed:'Đã xác nhận',Completed:'Đã hoàn tất',Cancelled:'Đã hủy',Rejected:'Đã từ chối'};
 AC.documents={
  links(id){return `<div class="document-actions"><a class="btn small" href="/chung-tu/${Number(id)}/hoa-don" target="_blank" rel="noopener">Xem / In hóa đơn</a><a class="btn small" href="/chung-tu/${Number(id)}/hop-dong" target="_blank" rel="noopener">Xem / In hợp đồng mua xe</a></div>`;},
  card(o,admin=false){const active=['Pending','Confirmed'].includes(o.status);return `<article class="panel document-card"><h3>Đơn #${o.id} · ${esc(states[o.status]||o.status)}</h3><p>${esc(o.customer||'')} · <strong>${AC.money(o.total)}</strong></p><p>${o.items.map(i=>`${esc(i.name)} × ${i.quantity}`).join(', ')}</p><dl class="document-deadlines"><div><dt>Hạn thanh toán</dt><dd>${day(o.paymentDueAt)}${active&&o.paymentStatus!=='Paid'&&o.paymentDueAt&&new Date(o.paymentDueAt)<new Date()?' · Quá hạn':''}</dd></div><div><dt>Ngày giao xe dự kiến</dt><dd>${day(o.deliveryDueAt)}</dd></div><div><dt>Thời hạn bảo hành</dt><dd>${o.warrantyMonths==null?'Chưa thỏa thuận':esc(o.warrantyMonths)+' tháng từ ngày bàn giao'}</dd></div><div><dt>Ngày hoàn tất bàn giao</dt><dd>${o.completedAt?day(o.completedAt):'Chưa bàn giao'}</dd></div></dl>${AC.documents.links(o.id)}${admin&&active?`<button class="btn small primary" data-edit-terms="${o.id}">Cập nhật thời hạn</button>`:''}${o.status==='Pending'?'<p class="fine-print">Hợp đồng ở dạng dự thảo khi đơn chưa được xác nhận.</p>':''}</article>`;}
 };
 document.addEventListener('click',async event=>{
  const edit=event.target.closest('[data-edit-terms]');if(!edit)return;
  edit.disabled=true;
  try{
   const o=await AC.api(`orders/${Number(edit.dataset.editTerms)}/documents`);
   const dialog=document.createElement('dialog');dialog.className='app-dialog';
   dialog.innerHTML=`<button type="button" class="dialog-close" data-close aria-label="Đóng">×</button><h2>Thời hạn đơn #${o.id}</h2><form class="document-terms-form"><label>Hạn thanh toán<input type="date" name="paymentDueAt" value="${inputDay(o.paymentDueAt)}" min="${inputDay(o.createdAt)}"></label><label>Ngày giao xe dự kiến<input type="date" name="deliveryDueAt" value="${inputDay(o.deliveryDueAt)}" min="${inputDay(o.createdAt)}"></label><label>Thời hạn bảo hành (tháng)<input type="number" name="warrantyMonths" value="${esc(o.warrantyMonths??'')}" min="0" max="120" step="1"></label><p class="fine-print">Để trống nếu chưa thỏa thuận. Bảo hành tính từ ngày hoàn tất bàn giao; nhập 0 nếu không có bảo hành. Các ngày theo giờ Việt Nam.</p><button class="btn primary">Lưu thời hạn</button><p role="alert" class="terms-error" hidden></p></form>`;
   dialog.addEventListener('close',()=>dialog.remove());document.body.appendChild(dialog);dialog.showModal();
   dialog.querySelector('form').onsubmit=async e=>{
    e.preventDefault();const submit=e.target.querySelector('button'),error=e.target.querySelector('.terms-error');submit.disabled=true;error.hidden=true;
    const data=new FormData(e.target),dateValue=name=>data.get(name)?data.get(name)+'T23:59:59+07:00':null;
    try{
     await AC.api(`orders/${o.id}/terms`,'PUT',{paymentDueAt:dateValue('paymentDueAt'),deliveryDueAt:dateValue('deliveryDueAt'),warrantyMonths:data.get('warrantyMonths')===''?null:Number(data.get('warrantyMonths')),rowVersion:o.rowVersion});
     dialog.close();AC.toast('Đã cập nhật thời hạn.');document.dispatchEvent(new Event('order-terms-updated'));
    }catch(e){error.textContent=e.message;error.hidden=false;}finally{submit.disabled=false;}
   };
  }catch(e){AC.toast(e.message,true);}finally{edit.disabled=false;}
 });
})();
