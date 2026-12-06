using LocalSpt5Esp;
using UnityEngine;
using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

int checks=0;
void Check(bool pass,string label){checks++;if(!pass)throw new InvalidOperationException(label);}
void Reject(Action action,string label){bool failed=false;try{action();}catch(InvalidOperationException){failed=true;}Check(failed,label);}
MeshRenderer Renderer(params Material[] materials){var slots=new Il2CppReferenceArray<Material>(materials.Length);for(int i=0;i<materials.Length;i++)slots[i]=materials[i];return new(){sharedMaterials=slots};}
Material Native(string property,string colorProperty,Texture texture,Color color){var m=Material.MakeSource();m.Values[property]=texture;m.Values[colorProperty]=color;m.Scales[property]=new(2,3);m.Offsets[property]=new(.2f,.3f);return m;}
var texture=new Texture();var orange=new Color(.9f,.3f,.1f,0);
var original=Native("_MainTex","_Color",texture,orange);
var alternateTexture=new Texture();var alternate=Native("_BaseMap","_BaseColor",alternateTexture,new(.2f,.7f,.4f,.8f));
var root=new GameObject();var first=Renderer(original,alternate,original);var second=Renderer(original);root.Renderers.AddRange([first,second]);
var count=Material.Created.Count;
var appearance=new PlacementPreviewMaterials(root,true);
var ghost=first.sharedMaterials[0];var other=first.sharedMaterials[1];
Check(ghost!=original&&other!=alternate,"preview owns new materials");
Check(ghost==first.sharedMaterials[2]&&ghost==second.sharedMaterials[0],"shared source slots reuse preview material across meshes");
Check(Material.Created.Count-count==2,"one owned material per distinct source");
var opaque=(RenderTexture)ghost.mainTexture!;var alternateOpaque=(RenderTexture)other.mainTexture!;
Check(opaque.Source==texture&&alternateOpaque.Source==alternateTexture,"each opaque native texture is copied on GPU without using gloss as transparency");
Check(ghost.color==new Color(orange.r,orange.g,orange.b,.3f),"native RGB survives; opaque shader metadata alpha zero does not hide preview");
Check(ghost.mainTextureScale==new Vector2(2,3)&&ghost.mainTextureOffset==new Vector2(.2f,.3f),"texture tiling and offset survive");
Check((Color)original.Values["_Color"]==orange&&original.Values["_MainTex"]==texture&&original.Destructions==0,"source material properties remain untouched");
Check(!first.receiveShadows&&!first.allowOcclusionWhenDynamic&&first.shadowCastingMode==ShadowCastingMode.Off,"preview meshes do not cast opaque shadows");
foreach(bool through in new[]{false,true})foreach(bool valid in new[]{false,true}){
 appearance.Update(through,valid);
 int depth=(int)(through?CompareFunction.Always:CompareFunction.LessEqual);
 Check((int)ghost.Values["unity_GUIZTestMode"]==depth&&(int)ghost.Values["_ZTest"]==depth,"texture and color shader depth settings track overlap policy");
 Check(ghost.color==new Color(orange.r,orange.g,orange.b,.3f),"invalid textured preview retains native RGB and opacity");
 Check(ghost.mainTexture==opaque,"state changes retain texture references");
}
appearance.Dispose();appearance.Dispose();
Check(ghost.Destructions==1&&other.Destructions==1,"owned preview materials release exactly once");
Check(opaque.Destructions==1&&opaque.Releases==1&&alternateOpaque.Destructions==1,"owned RGB copies release exactly once");
Check(original.Destructions==0&&alternate.Destructions==0&&texture.Destructions==0,"disposing never destroys source assets");
var tintedRoot=new GameObject();var tintedRenderer=Renderer(original,alternate);tintedRoot.Renderers.Add(tintedRenderer);
using(var tint=new PlacementPreviewMaterials(tintedRoot,false)){
 var material=tintedRenderer.sharedMaterials[0];
 Check(material==tintedRenderer.sharedMaterials[1],"tinted mode shares a single owned material");
 tint.Update(false,true);Check(material.color==new Color(.15f,.85f,.6f,.43f),"valid tint retains previous green preview");
 tint.Update(true,false);Check(material.color==new Color(1,.25f,.22f,.55f),"invalid tint retains previous red preview");
 Check((int)material.Values["_ZTest"]==(int)CompareFunction.Always,"colored preview still supports through geometry");
}
var noMaterial=new GameObject();var missing=Renderer(new Material[]{null!});noMaterial.Renderers.Add(missing);
using(var preview=new PlacementPreviewMaterials(noMaterial,true)){
 Check(missing.sharedMaterials[0].mainTexture==Texture2D.whiteTexture,"missing material uses neutral texture");
 Check(missing.sharedMaterials[0].color==new Color(1,1,1,.3f),"missing material remains translucent without tint");
}
var shadowRoot=new GameObject();var shadowSource=new Material(new Shader("shadow"));var mixed=Renderer(original,shadowSource);shadowRoot.Renderers.Add(mixed);
using(var preview=new PlacementPreviewMaterials(shadowRoot,true)){
 Check(mixed.sharedMaterials[0].color.a==.3f&&mixed.sharedMaterials[1].color.a==0,"native shadow-only slots never turn into white opaque proxy meshes");
}
var mixedTint=new GameObject();var shadowFirst=Renderer(shadowSource,original);mixedTint.Renderers.Add(shadowFirst);
using(var preview=new PlacementPreviewMaterials(mixedTint,false)){
 Check(shadowFirst.sharedMaterials[0].color.a==0&&shadowFirst.sharedMaterials[1].color.a==.43f,"a shadow slot cannot hide visible slots in shared tint mode");
}
var cutoutSource=Native("_MainTex","_Color",texture,orange);cutoutSource.Tag="TransparentCutout";
var cutoutRoot=new GameObject();var cutout=Renderer(cutoutSource);cutoutRoot.Renderers.Add(cutout);
using(var preview=new PlacementPreviewMaterials(cutoutRoot,true))Check(cutout.sharedMaterials[0].mainTexture==texture,"native cutout coverage is preserved instead of filled in");
count=Material.Created.Count;
using(var empty=new PlacementPreviewMaterials(new GameObject(),true)){}
Check(Material.Created.Count==count,"empty model allocates no materials");
var failRoot=new GameObject();failRoot.Renderers.Add(Renderer(original));
Material.FailTextureRead=true;
try{Reject(()=>new PlacementPreviewMaterials(failRoot,true),"material setup failure is reported");}
finally{Material.FailTextureRead=false;}
Check(Material.Created.Last().Destructions==1,"partial setup failure releases newly allocated material");
var shader=Shader.Available["UI/Default"];shader.isSupported=false;
try{Reject(()=>new PlacementPreviewMaterials(root,true),"unsupported shader does not silently produce opaque or colored preview");}
finally{shader.isSupported=true;}
// Exercise a large modded material list without an editor-imposed material cap.
var many=new GameObject();many.Renderers.Add(Renderer(Enumerable.Range(0,10001).Select(_=>Material.MakeSource()).ToArray()));
using(var preview=new PlacementPreviewMaterials(many,true))Check(many.Renderers[0].sharedMaterials.Length==10001,"all material slots are preserved");
Console.WriteLine($"PASS {checks} placement preview texture, opacity, depth, material ownership and cleanup checks");
