using System;
using UnityEngine;
using UnityEngine.UI;
namespace Echoes.RunStatistics
{
    public static class DemoResultsPanel
    {
        public static void Create(Transform parent, DemoRunSnapshot data, Font font)
        {
            if (data == null) return;
            var go = new GameObject("RunStatistics", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var panel = go.GetComponent<RectTransform>(); panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);
            panel.anchoredPosition=new Vector2(0,5); panel.sizeDelta=new Vector2(1160,540);
            var background = go.GetComponent<Image>(); background.color=new Color(.025f,.018f,.021f,.87f); background.raycastTarget=false;
            Color gold=new Color(.95f,.84f,.64f), light=new Color(.9f,.86f,.8f);
            Label(panel,font,new Vector2(-270,205),new Vector2(520,44),27,"ENEMIGOS DERROTADOS",gold);
            Label(panel,font,new Vector2(-270,143),new Vector2(520,74),53,data.enemiesDefeated.ToString(),Color.white);
            Label(panel,font,new Vector2(-270,64),new Vector2(530,95),23,
                "Esbirros: "+data.esbirrosDefeated+"   ·   Lloronas: "+data.lloronasDefeated+"\nJefes: "+data.gluttonyDefeatedCount+"   ·   Otros: "+data.otherEnemiesDefeated+"\nEspeciales adicionales: "+data.otherSpecialEnemiesDefeated,light);
            Label(panel,font,new Vector2(270,205),new Vector2(520,44),27,"ALMAS ABSORBIDAS",gold);
            Label(panel,font,new Vector2(270,143),new Vector2(520,74),53,data.soulsAbsorbed.ToString(),Color.white);
            Label(panel,font,new Vector2(270,64),new Vector2(530,95),23,
                "Rojas: "+data.healingSoulsAbsorbed+"   ·   Azules: "+data.doubleJumpSoulsAbsorbed+"\nEspeciales: "+data.specialSoulsAbsorbed+"   ·   Puntos ganados: "+data.soulPointsEarned,light);
            Label(panel,font,new Vector2(-270,-65),new Vector2(520,44),27,"TIEMPO TOTAL",gold);
            Label(panel,font,new Vector2(-270,-121),new Vector2(520,70),42,FormatDuration(data.elapsedSeconds),Color.white);
            Label(panel,font,new Vector2(270,-65),new Vector2(520,44),27,"MUERTES / INTENTOS",gold);
            Label(panel,font,new Vector2(270,-121),new Vector2(520,70),42,data.playerDeaths+" / "+data.attempts,Color.white);
            Label(panel,font,new Vector2(0,-222),new Vector2(1060,48),24,
                data.demoCompleted ? "Pisos completados: 2 / 2   ·   Pecado de la Gula derrotado" : "Resumen de la partida en curso (vista previa)",light);
        }
        public static string FormatDuration(double seconds)
        {
            TimeSpan t=TimeSpan.FromSeconds(Math.Max(0,seconds));
            return ((int)t.TotalHours).ToString("00")+":"+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00")+"."+(t.Milliseconds/10).ToString("00");
        }
        static void Label(Transform parent,Font font,Vector2 at,Vector2 size,int fontSize,string value,Color color)
        {
            var go=new GameObject("Statistic",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var text=go.GetComponent<Text>();var r=text.rectTransform;r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.anchoredPosition=at;r.sizeDelta=size;
            text.font=font!=null?font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=fontSize;text.alignment=TextAnchor.MiddleCenter;
            text.color=color;text.text=value;text.raycastTarget=false;
        }
    }
}
