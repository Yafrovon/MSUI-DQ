"""DEC-051: source targeting frame, race portraits and MainMenuBar endcaps."""
import json
from pathlib import Path
r=Path(__file__).resolve().parents[1]
p=r/'data/build/ui.json';d=json.loads(p.read_text(encoding='utf-8-sig'))
d['textures'].update({'race-portraits':r'Interface\Glues\CharacterCreate\UI-CharacterCreate-Races.blp','action-endcap':r'Interface\MainMenuBar\UI-MainMenuBar-EndCap-Dwarf.blp','action-bar':r'Interface\MainMenuBar\UI-MainMenuBar-Dwarf.blp','wow-logo':r'Interface\Glues\Common\Glues-WoW-Logo.blp','blood-red':r'Spells\BLOODSPURTSMALL01.blp','blood-green':r'Particles\BloodSpurts\BloodSpurtGreenSmall01.blp'})
p.write_text(json.dumps(d,indent=2)+'\n')
p=r/'godot/scripts/Hud/StatusBar.cs';s=p.read_text(encoding='utf-8-sig')
a=s.index('        // ── Portrait block:');b=s.index('        // ── Attacks:',a)
s=s[:a]+'''        // DEC-051: source frame mirrored so the selected portrait is on the left.
        float u=h/1080f;
        var panel=new Control {Position=new Vector2(10,h-218*u),Size=new Vector2(520,218)*u,MouseFilter=MouseFilterEnum.Ignore};AddChild(panel);
        TextureRect Art(Control parent,Texture2D? tex,Vector2 pos,Vector2 size,Color? tint=null,bool flip=false)
        {var image=new TextureRect{Texture=tex,Position=pos*u,Size=size*u,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore,FlipH=flip,Modulate=tint??Colors.White};parent.AddChild(image);return image;}
        Label Text(Control parent,string text,Vector2 pos,Vector2 size,int fontSize,Color color)
        {var label=new Label{Text=text,Position=pos*u,Size=size*u,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MouseFilter=MouseFilterEnum.Ignore};Style(label,skurri,(int)(fontSize*u),color);parent.AddChild(label);return label;}
        _portrait=Art(panel,_art.RacePortrait(_voice()),new Vector2(85,29),new Vector2(126,126));
        var mask=new ShaderMaterial{Shader=new Shader{Code="shader_type canvas_item; void fragment(){vec4 c=texture(TEXTURE,UV); if(distance(UV,vec2(0.5))>0.5)discard; COLOR=c*COLOR;}"}};_portrait.Material=mask;
        Art(panel,_art.Texture("status-bar"),new Vector2(211,46),new Vector2(245,40),new Color(.16f,.03f,.02f));
        _healthFill=Art(panel,_art.Texture("status-bar"),new Vector2(211,46),new Vector2(245,40),new Color(.7f,.03f,.01f));_healthFillWidth=245*u;
        Art(panel,_art.Texture("status-bar"),new Vector2(211,87),new Vector2(245,26),new Color(.18f,.15f,.03f));
        _armorFill=Art(panel,_art.Texture("status-bar"),new Vector2(211,87),new Vector2(245,26),new Color(.65f,.5f,.12f));
        Art(panel,_art.Texture("targeting-frame"),Vector2.Zero,new Vector2(512,256),flip:true);
        _health=Text(panel,"100",new Vector2(218,32),new Vector2(232,59),58,HealthRed);
        _armor=Text(panel,"0",new Vector2(218,80),new Vector2(232,40),32,ArmorYellow);
        Text(panel,"HEALTH",new Vector2(220,15),new Vector2(230,23),17,LabelGold);
        Text(panel,"ARMOR",new Vector2(222,114),new Vector2(225,23),15,LabelGold);
        _powerCaption=Text(panel,"MAGIC POWER",new Vector2(93,164),new Vector2(216,28),19,LabelGold);
        _powerFill=Art(panel,_art.Texture("status-bar"),new Vector2(313,164),new Vector2(144,34),new Color(.1f,.2f,.5f));_powerFillWidth=144*u;
        _power=Text(panel,"∞",new Vector2(314,154),new Vector2(142,52),39,ManaBlue);
        _keys=new HBoxContainer{Position=new Vector2(22,167)*u,Size=new Vector2(64,36)*u,MouseFilter=MouseFilterEnum.Ignore};panel.AddChild(_keys);

'''+s[b:]
s=s.replace('    private TextureRect _healthFill = null!, _powerFill = null!;','    private TextureRect _healthFill = null!, _powerFill = null!, _armorFill = null!, _portrait = null!;\n    private readonly Func<string> _voice;\n    private TextureRect _barBack=null!, _leftCap=null!, _rightCap=null!;')
s=s.replace('Func<ArsenalInput>? input = null)','Func<ArsenalInput>? input = null, Func<string>? voice = null)')
s=s.replace('        _input = input;','        _input = input;\n        _voice = voice ?? (()=>"human-male");')
s=s.replace('        // ── Arsenal: top-left, empty until found','        // ── Arsenal: top-left, empty until found')
s=s.replace('        var slots = new HBoxContainer', '''        var arsenalBack=new TextureRect{Texture=_art.BarPlate(),Position=new Vector2(10,10),Size=new Vector2(slot*5+48,slot+small+22),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,MouseFilter=MouseFilterEnum.Ignore};AddChild(arsenalBack);
        var slots = new HBoxContainer''')
s=s.replace('        _modesRoot.AddChild(_weaponName);','''        _modesRoot.AddChild(_weaponName);
        _barBack=Art(_modesRoot,_art.BarPlate(),Vector2.Zero,new Vector2(240,86));
        _leftCap=Art(_modesRoot,_art.Texture("action-endcap"),Vector2.Zero,new Vector2(128,128));
        _rightCap=Art(_modesRoot,_art.Texture("action-endcap"),Vector2.Zero,new Vector2(128,128),flip:true);''')
s=s.replace('        float x = -total * 0.5f;','''        float x = -total * 0.5f;
        _barBack.Position=new Vector2(x-12,-4);_barBack.Size=new Vector2(total+24,_modeSize+24);
        float cap=_modeSize*1.8f;
        _leftCap.Position=new Vector2(x-cap*.9f,_modeSize-cap+16);_leftCap.Size=Vector2.One*cap;
        _rightCap.Position=new Vector2(-x-cap*.1f,_modeSize-cap+16);_rightCap.Size=Vector2.One*cap;''')
s=s.replace('        _armor.Text = v.Armor.ToString();','''        _armor.Text = v.Armor.ToString();
        _armorFill.Size=new Vector2(_healthFillWidth*Mathf.Clamp(v.Armor/200f,0,1),_armorFill.Size.Y);
        _portrait.Texture=_art.RacePortrait(_voice());
        _portrait.Modulate=v.Dead?new Color(.3f,.3f,.3f):v.Health<=25?new Color(1,.4f,.3f):Colors.White;''')
p.write_text(s,encoding='utf-8')
