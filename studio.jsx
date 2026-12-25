import React,{useState as state,useEffect,useRef} from 'react'
import {createRoot} from 'react-dom/client'
import {toast,Toaster} from 'sonner'
import {Command} from 'cmdk'
import {OTPInput} from 'input-otp'
import NumberFlow from '@number-flow/react'
import useEmblaCarousel from 'embla-carousel-react'
import {DndContext,closestCenter} from '@dnd-kit/core'
import {SortableContext,useSortable,arrayMove,horizontalListSortingStrategy} from '@dnd-kit/sortable'
import {CSS} from '@dnd-kit/utilities'
import {DayPicker} from 'react-day-picker'
import 'react-day-picker/style.css'
import {zhCN} from 'date-fns/locale'
import {useDropzone} from 'react-dropzone'
import {useReactTable,getCoreRowModel,getSortedRowModel,getFilteredRowModel} from '@tanstack/react-table'
import {useFloating,offset,flip,shift,useDismiss,useClick,useInteractions,autoUpdate} from '@floating-ui/react'
import {CalendarDays,Hash,Search,ImagePlus,Check,Images,X,ArrowUpDown,ChevronLeft,ChevronRight,Layers,UsersRound,PenLine,ShieldCheck,GripVertical,ArrowRight,Command as Keys} from 'lucide-react'
import './style.css'
const host=window.chrome?.webview
function Fly({icon,label,children}){
 const [open,set]=state(false)
 const {refs,floatingStyles,context}=useFloating({open,onOpenChange:set,placement:'bottom-start',middleware:[offset(8),flip(),shift({padding:8})],whileElementsMounted:autoUpdate})
 const {getReferenceProps,getFloatingProps}=useInteractions([useClick(context),useDismiss(context)])
 return <><button ref={refs.setReference} {...getReferenceProps()}>{icon}{label}</button>{open&&<div className="popover" ref={refs.setFloating} style={floatingStyles} {...getFloatingProps()}>{children(()=>set(false))}</div>}</>
}
function Thumb({p,remove,show}){
 const {attributes,listeners,setNodeRef,transform,transition}=useSortable({id:p.id})
 return <div className="thumb" ref={setNodeRef} style={{transform:CSS.Transform.toString(transform),transition}}><img src={p.src} onClick={show}/><b {...attributes} {...listeners}><GripVertical/></b><button onClick={remove}><X/></button></div>
}
function Studio({initial}){
 const [body,write]=state(initial.text), [pics,photos]=state(initial.pics.map((src,i)=>({src,id:'p'+i}))),[chosen,select]=state(new Set(initial.selected)),[q,search]=state(''),[sort,order]=state([]),[palette,toggle]=state(false),[view,show]=state(-1),[otp,code]=state(''),[only,filter]=state(false)
 const text=useRef(),find=useRef()
 const [embla,api]=useEmblaCarousel({loop:true,startIndex:Math.max(view,0)})
 const rows=initial.rows
 const table=useReactTable({data:rows,columns:[{accessorKey:'name'}],state:{sorting:sort,globalFilter:q},onSortingChange:order,getCoreRowModel:getCoreRowModel(),getSortedRowModel:getSortedRowModel(),getFilteredRowModel:getFilteredRowModel()})
 const visible=table.getRowModel().rows.map(r=>r.original).filter(r=>!only||chosen.has(r.id))
 function change(items,on){const s=new Set(chosen);for(const r of items)if(!r.disabled)on?s.add(r.id):s.delete(r.id);select(s)}
 function insert(str){const t=text.current,a=t.selectionStart;write(body.slice(0,a)+str+body.slice(t.selectionEnd));requestAnimationFrame(()=>{t.focus();t.setSelectionRange(a+str.length,a+str.length)})}
 const drop=useDropzone({accept:{'image/png':[], 'image/jpeg':[], 'image/bmp':[]},maxSize:8388608,onDrop:async(files,bad)=>{
 if(bad.length)toast.error('仅支持 8 MB 以内的 PNG、JPG、BMP')
 if(!files.length)return
 if(files.length+pics.length>6)return toast.error('一次最多 6 张图片')
 try{const more=await Promise.all(files.map(async file=>{
 const src=await new Promise((ok,no)=>{let r=new FileReader();r.onload=()=>ok(r.result);r.onerror=no;r.readAsDataURL(file)})
 const img=new Image();img.src=src;await img.decode();if(img.width*img.height>16000000)throw Error()
 return {src,id:crypto.randomUUID?.()||String(Math.random())}
 }))
 photos(p=>[...p,...more].slice(0,6));toast.success('已加入 '+more.length+' 张图片')
 }catch{toast.error('图片无法读取或尺寸过大')}
 }})
 useEffect(()=>{function key(e){if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();toggle(v=>!v)}if(e.key==='Escape'){toggle(false);show(-1)}if(api&&e.key==='ArrowRight')api.scrollNext();if(api&&e.key==='ArrowLeft')api.scrollPrev()}
 window.addEventListener('keydown',key);return()=>window.removeEventListener('keydown',key)},[api])
 const actions={'编辑正文':()=>text.current.focus(),'查找群聊':()=>find.current.focus(),'添加图片':drop.open,'全选搜索结果':()=>change(visible,true),'清空选择':()=>select(new Set()),'预览图片':()=>pics.length?show(0):toast('请先添加图片')}
 return <div className={initial.dark?'app night':'app'}><Toaster position="top-center" richColors/>
 <header><i><Layers/></i><strong>图文工作台</strong><small>群消息助手　/　{initial.demo?'模拟体验':'群聊群发'}</small><button className="right" onClick={()=>toggle(true)}><Search/>快捷操作 <kbd>Ctrl K</kbd></button></header>
 <main><section><article className="editor"><h3><PenLine/>消息正文 <small className="right"><NumberFlow value={body.length}/> 字</small></h3>
 <textarea ref={text} placeholder="写下想分享的消息…" value={body} onChange={e=>write(e.target.value)}/>
 <nav><Fly icon={<CalendarDays/>} label="插入日期">{close=><DayPicker locale={zhCN} mode="single" onSelect={d=>{if(d)insert(d.getFullYear()+'年'+(d.getMonth()+1)+'月'+d.getDate()+'日');close()}}/>}</Fly>
 <Fly icon={<Hash/>} label="活动编号">{close=><><h3>插入六位活动编号</h3><OTPInput maxLength={6} pattern="^[0-9]*$" value={otp} onChange={code} render={({slots})=><div className="slots">{slots.map((s,i)=><b key={i} className={s.isActive?'active':''}>{s.char}</b>)}</div>}/><button className="primary" disabled={otp.length!==6} onClick={()=>{insert('活动编号 '+otp);code('');close()}}>插入正文</button></>}</Fly></nav></article>
 <article><h3><Images/>图片 <small>{pics.length} / 6</small><small className="right">拖动手柄调整顺序</small></h3>
 <div {...drop.getRootProps()} className={'drop '+(drop.isDragActive?'active':'')}><input {...drop.getInputProps()}/><ImagePlus/><b>拖图片到这里，或点击选择</b><small>PNG · JPG · BMP　每张 ≤ 8 MB</small></div>
 <div className="strip"><DndContext collisionDetection={closestCenter} onDragEnd={({active,over})=>{if(over)photos(arrayMove(pics,pics.findIndex(p=>p.id===active.id),pics.findIndex(p=>p.id===over.id)))}}><SortableContext items={pics} strategy={horizontalListSortingStrategy}>{pics.map((p,i)=><Thumb key={p.id} p={p} show={()=>show(i)} remove={()=>photos(pics.filter(v=>v!==p))}/>)}</SortableContext></DndContext></div>
 <small>按排列顺序逐张发送，最后发送文字。</small></article></section>
 <article className="groups"><h3><UsersRound/>接收群聊 <button className={'right '+(only?'active':'')} onClick={()=>filter(!only)}>{only?'查看全部':'只看已选'} · <NumberFlow value={chosen.size}/></button></h3>
 <label className="search"><Search/><input ref={find} placeholder="搜索群聊名称" value={q} onChange={e=>search(e.target.value)}/>{q&&<X onClick={()=>search('')}/>}</label>
 <nav><button onClick={table.getColumn('name').getToggleSortingHandler()}>群名 <ArrowUpDown/></button><button className="right" onClick={()=>change(visible,true)}>全选当前</button><button onClick={()=>change(visible,false)}>取消当前</button></nav>
 <div className="rows">{visible.map(r=><label key={r.id} className={chosen.has(r.id)?'row picked':'row'}><input type="checkbox" disabled={r.disabled} checked={chosen.has(r.id)} onChange={e=>change([r],e.target.checked)}/>{r.pic?<img src={r.pic}/>:<><i style={{background:['#477de0','#8271d9','#319d94','#ca8154'][r.id%4]}}>{Array.from(r.name)[0]}</i><span>{r.name}</span></>}{r.disabled?<small>不可选</small>:chosen.has(r.id)&&<Check className="right"/>}</label>)}
 {!visible.length&&<center>{rows.length?'没有匹配的群聊':'请先在主界面读取群聊'}</center>}</div></article></main>
 <footer><ShieldCheck/><small>仅应用到草稿，不会立即发送</small><button className="right" onClick={()=>host?.postMessage('cancel')}>取消</button><button className="primary" onClick={()=>host?.postMessage(JSON.stringify({body,ids:[...chosen],pics:pics.map(p=>p.src)}))}>应用草稿 <ArrowRight/></button></footer>
 {palette&&<div className="veil" onClick={()=>toggle(false)}><Command onClick={e=>e.stopPropagation()}><Command.Input autoFocus placeholder="搜索操作…"/><Command.List><Command.Empty>没有找到操作</Command.Empty>{Object.entries(actions).map(([name,fn])=><Command.Item key={name} onSelect={()=>{toggle(false);fn()}}><Keys/>{name}</Command.Item>)}</Command.List></Command></div>}
 {view>=0&&<div className="veil"><button onClick={()=>api?.scrollPrev()}><ChevronLeft/></button><div className="carousel" ref={embla}><div>{pics.map(p=><img key={p.id} src={p.src}/>)}</div></div><button onClick={()=>api?.scrollNext()}><ChevronRight/></button><button className="exit" onClick={()=>show(-1)}><X/></button></div>}</div>
}
function start(initial){createRoot(document.getElementById('root')).render(<Studio initial={initial}/>)}
if(host){host.addEventListener('message',e=>start(e.data));host.postMessage('ready')}else window.preview=start
