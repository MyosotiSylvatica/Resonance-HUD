using UnityEngine;
using BepInEx.Configuration;
namespace ResonanceHUD;
public sealed partial class Plugin
{
    static readonly ConfigEntry<int>[] kit = new ConfigEntry<int>[8];
    static readonly string[] options = {
        "短角|轻旋|针尖|关闭|原版", "斜肩|直边|能量盾|关闭",
        "双线|内弹|外弹|针尖|关闭|原版","骷髅|勋章|双箭头|关闭",
        "居中|名字#类别|淘汰|关闭","关闭|单发|累计","上方|右侧|左侧","关闭|开启"
    };
    static readonly string[] names = {"Hit","Plate","Finisher","Badge","Caption","Damage","Position","XP"};
    static readonly string[] kits = {"40500011","00000001","11231001","22332200","20101111","12210210","01323000","33433200"};
    void BindFeedbackKit()
    {
        for(int i=0;i<8;i++) if(i!=5)
            kit[i]=Config.Bind("02 Feedback styles",names[i],i==2?5:kits[0][i]-'0',
                new ConfigDescription(names[i],new AcceptableValueRange<int>(0,options[i].Split('|').Length-1),
                new ConfigurationManagerAttributes{Browsable=false}));
    }
    internal static int Kit(int i) => i==5 ? damageNumbers?.Value!=true?0:sumDamage.Value?2:1
        : i==1 && armor?.Value==false ? 3 : kit[i]?.Value ?? (i==2?5:kits[0][i]-'0');
    static void SetKit(int i,int n)
    {
        if(i==5){damageNumbers.Value=n!=0;if(n!=0) sumDamage.Value=n==2;return;}
        if(i==1){
            armor.Value=n!=3;
            if(n==3)return;
        }
        if(i==6 && Kit(6)!=n && (damageNumbers.Value || edit==8)) foreach(int j in new[]{14,16,17}) places[j].X.Value=places[j].Y.Value=-1;
        kit[i].Value=n;
    }
    static void FeedbackKitPage()
    {
        bool mix=edit==8;
        if(DetailButton(new Rect(404,156,360,30),mix?Localize("‹ Presets","‹ 返回样式","‹ Стили"):Localize("Mix components ›","单独混搭 ›","Настроить ›")))
            edit=mix?7:8;
        string[] labels=Localize("Default|Battlefield 6|Warzone|Apex|Mix 01 · Single|Mix 02 · Total|Icon only|Damage only",
            "默认|战地 6|战区|Apex|混搭 01 · 单发|混搭 02 · 累计|极简 · 纯图标|仅伤害",
            "Обычный|Battlefield 6|Warzone|Apex|Микс 01|Микс 02|Значок|Урон").Split('|');
        string[] fields=Localize("Hit|Armor|Kill|Icon|Text|Damage|Position|XP","命中四角|护甲|击杀四角|图标|文字|伤害|位置|经验","Удар|Броня|Убийство|Знак|Текст|Урон|Позиция|Опыт").Split('|');
        string[] en={"Short|Spin|Needle|Off|Default","Plate|Flat|Shield|Off","Double|In|Out|Needle|Off|Default","Skull|Medal|Arrows|Off","Center|Name|Elim.|Off","Off|Single|Total","Top|Right|Left","Off|On"};
        string[] ru={"Корот.|Поворот|Игла|Нет|База","Скос|Плита|Щит|Нет","Двойн.|Внутрь|Наружу|Игла|Нет|База","Череп|Медаль|Стрелки|Нет","Центр|Имя|Убит|Нет","Нет|Разово|Сумма","Вверх|Справа|Слева","Нет|Да"};
        for(int i=0;i<8;i++){
            var r=new Rect(404+i%2*182,192+i/2*41,178,37);
            var opts=Localize(en[i],options[i],ru[i]).Split('|');
            bool active=!mix;
            for(int j=0;j<8 && active;j++) active=Kit(j)==kits[i][j]-'0';
            if(DetailButton(r,mix?fields[i]+" · "+opts[Kit(i)]:labels[i])){
                if(mix) SetKit(i,(Kit(i)+1)%opts.Length);
                else for(int j=0;j<8;j++) SetKit(j,kits[i][j]-'0');
                Replay(mix && i==0?0:mix && i==1?1:6);
            }
            if(active) DrawSettingFill(r.x,r.yMax-3,r.width,3,Ice);
        }
    }
}
