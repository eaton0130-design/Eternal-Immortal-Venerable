using System;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 工坊所有模組畫面的基底：跟遊戲一樣是 UserControl，
    /// 只靠 Visible + BringToFront 切換，不另開視窗（對話框除外）。
    /// </summary>
    public abstract class ForgeView : UserControl
    {
        protected ForgeView(ForgeForm host, string moduleName)
        {
            Host = host;
            ModuleName = moduleName;
            Dock = DockStyle.Fill;
            Visible = false;
            Font = Ui.BaseFont;
        }

        protected ForgeForm Host { get; }

        public string ModuleName { get; }

        /// <summary>有沒有還沒存檔的變更（關閉工坊時會詢問）。</summary>
        public virtual bool HasUnsavedChanges => false;

        public abstract void FocusFirst();

        /// <summary>每次切換到這個模組時呼叫。</summary>
        public virtual void OnActivate()
        {
        }

        /// <summary>F2 重新整理。</summary>
        public virtual void OnRefresh()
        {
            OnActivate();
        }

        /// <summary>Ctrl+S。</summary>
        public virtual void OnSave()
        {
        }
    }
}
