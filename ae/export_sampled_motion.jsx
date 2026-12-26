/* MotionBridge sampled movement. Reads world bases from AE's expression engine.
   Export from a copy. One fixed camera per 3D pass, linear nested time without remap.
   Each pass uses its own pixel space. A node stores origin (at anchor), three basis
   vectors, anchor, opacity, zoom and four independent AE reference corners. */
(function(){
 var panel=$.global.FeshXMotionBridgeOptions;
    var mbText = panel && panel.localize || function (text) { return text; };
 if(!panel||!panel.motionWorkArea)panel=null;
 var options=panel?null:$.global.FeshXMotionSampleOptions;
 var file, temp, folder;
 function quote(s){return '"'+String(s).replace(/\\/g,"\\\\").replace(/"/g,'\\"').replace(/[\x00-\x1f]/g,' ')+'"'}
 function number(n){if(!isFinite(n))throw Error(mbText("运动数值无效"));return Math.round(n*1000000)/1000000}
 function fail(s){throw Error(s)}
 function note(s){if(options&&options.log)options.log(s)}
 function compById(id){var c=app.project.itemByID(id);if(!(c instanceof CompItem))fail(mbText("合成无效: ")+id);return c}
 function exportPass(pass,first,count,fps){
  var original=compById(pass.id),indices=pass.indices||[],steps=[],header=[],cam=0,i;
  if(!indices.length)for(i=1;i<=original.numLayers;i++){
   var layer=original.layer(i);
   if(layer.enabled&&(layer.hasVideo||layer.matchName==="ADBE Camera Layer"))indices.push(i);
  }
  if(!indices.length||original.pixelAspect!==1)fail(mbText("请使用方形像素并选择有效图层。"));
  var c=original.duplicate();temp=c;
  // With motion blur enabled AE can evaluate the camera used by toComp at
  // shutter open while toWorld uses frame time. Measure both at frame time.
  // The original comp and the rendered reference keep their shutter settings.
  c.motionBlur=false;
  var probe=c.layers.addText("motion");probe.moveToEnd();probe.enabled=false;
  var prop=probe.property("ADBE Text Properties").property("ADBE Text Document");
  for(i=0;i<indices.length;i++){
   var k=indices[i],l=c.layer(k),camera=l.matchName==="ADBE Camera Layer";
   var kind=camera?2:((l.threeDLayer&&!pass.flatten)?1:0);
   if(camera&&++cam>1)fail(mbText("采样前请按相机切换点分段。"));
   var w=camera?0:l.width||c.width,h=camera?0:l.height||c.height;
   header.push('{"index":'+k+',"name":'+quote(l.name)+',"kind":'+kind+',"w":'+w+',"h":'+h+'}');
   steps.push("sample(thisComp.layer("+k+"),"+kind+","+w+","+h+");");
  }
  // toWorld displacement over 100 local pixels captures scale and parent transforms.
  prop.expression=[
   "var r=[];",
   "function vec(v){r.push(v[0],v[1],v.length>2?v[2]:0);}",
   "function axis(a,b){r.push((b[0]-a[0])/100,(b[1]-a[1])/100,((b[2]||0)-(a[2]||0))/100);}",
   "function corner(v){r.push(v[0],v[1]);}",
   "function sample(l,k,w,h){",
   "var isCam=k===2,anc=isCam?[0,0,0]:l.anchorPoint.value;",
   "var a=l.toWorld([0,0,0]);",
   "vec(l.toWorld(anc));axis(a,l.toWorld([100,0,0]));axis(a,l.toWorld([0,100,0]));",
   "if(k===0){vec([0,0,1])}else{axis(a,l.toWorld([0,0,100]))}",
   "vec(anc);r.push(isCam?100:(time>=l.inPoint&&time<l.outPoint?l.opacity.value:0),isCam?l.zoom.value:0);",
   "if(isCam){r.push(0,0,0,0,0,0,0,0)}else{corner(l.toComp([0,0,0]));corner(l.toComp([w,0,0]));corner(l.toComp([0,h,0]));corner(l.toComp([w,h,0]))}",
   "}",steps.join("\n"),'r.join(",");'
  ].join("\n");
  if(prop.expressionError)fail(prop.expressionError);
  file.writeln('{"id":'+pass.id+',"name":'+quote(original.name)+',"width":'+c.width+',"height":'+c.height+',"sampleTime":"frame","nodes":['+header.join(",")+'],"frames":[');
  for(var n=0;n<count;n++){
   var t=((first+n)/fps-(pass.offset||0))*(pass.speed||1);
   var fields=prop.valueAtTime(t,false).text.split(",");
   if(fields.length!==indices.length*25||prop.expressionError)fail(mbText("无效采样 ")+n+" "+prop.expressionError+" "+fields.length);
   for(var z=0;z<fields.length;z++){
    if(!fields[z].length)fail(mbText("采样字段为空，帧号 ")+n);
    fields[z]=number(Number(fields[z]));
   }
   file.writeln((n?",":"")+'{"v":['+fields.join(",")+']}');
  }
  file.writeln("]}");probe.remove();c.remove();temp=null;note(original.name+" "+count+" frames, "+indices.length+" nodes");
 }
 try{
  if(!options){
    var active=app.project.activeItem;
    if(!(active instanceof CompItem))fail(mbText("请打开目标合成。"));
    folder=panel?new Folder(panel.outputFolder):Folder.selectDialog(mbText("选择运动数据的输出目录"));if(!folder)return;
    var sel=[],chosen=active.selectedLayers,only=panel?panel.selectedOnly:chosen.length>0;
    var start=active.workAreaStart,end=start+active.workAreaDuration,cameraIndex=0,hasPlane=false;
    for(var j=1;j<=active.numLayers;j++){
     var l=active.layer(j);
     if(!l.enabled||l.inPoint>=end||l.outPoint<=start)continue;
     if(l.matchName==="ADBE Camera Layer"){
      if(cameraIndex||l.inPoint>start+0.000001||l.outPoint<end-0.000001)fail(mbText("请按相机切换点分割工作区。"));
      cameraIndex=j;
     }else if(l.hasVideo&&!l.nullLayer&&!l.adjustmentLayer&&!l.guideLayer&&(!only||l.selected)){
      sel.push(j);
      if(l.threeDLayer)hasPlane=true;
     }
    }
    if(!sel.length)fail(mbText("工作区内没有可采样的可见图层。"));
    if(hasPlane&&!cameraIndex)fail(mbText("请为 3D 图层添加贯穿工作区的相机。"));
    if(cameraIndex)sel.push(cameraIndex);
    options={path:folder.fsName+"/Motion-"+new Date().getTime()+".json",first:Math.round(start*active.frameRate),
      count:Math.round(active.workAreaDuration*active.frameRate),fps:active.frameRate,passes:[{id:active.id,indices:sel}],interactive:!panel};
  }
  var first=options.first,count=options.count,fps=options.fps;
  if(!(isFinite(fps)&&fps>0&&isFinite(count)&&count>=1&&count===Math.floor(count)&&isFinite(first)&&first>=0&&first===Math.floor(first)&&options.passes.length))fail(mbText("导出范围无效。"));
  file=File(options.path+".partial");file.encoding="UTF-8";
  if(File(options.path).exists||file.exists||!file.open("w"))fail(mbText("请选择新的输出路径。"));
  file.writeln('{"format":"motionbridge-motion-1","fps":'+number(fps)+',"first":'+first+',"count":'+count+',"passes":[');
  for(var i=0;i<options.passes.length;i++){if(i)file.writeln(",");exportPass(options.passes[i],first,count,fps)}
  file.writeln("]}");file.close();
  if(!file.rename(File(options.path).name))fail(mbText("无法完成文件写入。"));
  file=null;note("DONE");
  if(panel)$.global.FeshXMotionBridgeResult={success:true,path:options.path,message:mbText("已采样 ")+count+mbText(" 帧，包含 ")+sel.length+mbText(" 条图层和相机记录。素材需要单独绑定。")};
  else if(options.interactive)alert(mbText("已导出运动采样\n")+options.path);
 }catch(e){
  var err=e.toString()+" @ "+e.line;note(err);
  if(panel)$.global.FeshXMotionBridgeResult={success:false,message:err};
  else if(!options||options.interactive)alert(err);
  else throw e;
 }
 finally{if(temp)temp.remove();if(file&&file.opened)file.close()}
})();
