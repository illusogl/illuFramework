using Illu.EventBus;
using UnityEngine;
using UnityEngine.Events;

namespace Illu.UI
{
    /// <summary>
    /// 面板基类：CanvasGroup 淡入淡出。面板预制体约定放在 Resources/UI/面板类名。
    /// </summary>
    public abstract class BasePanel : MonoBehaviour
    {
        protected CanvasGroup canvasGroup;
        public float alphaSpeed = 5;
        protected bool isShow = true;
        /// <summary>当前面板自己的淡出完成主题。</summary>
        private readonly EventTopic<BasePanel> _hidden = new();

        /// <summary>等淡出结束后执行的回调。</summary>
        private UnityAction _hideCallback;

        /// <summary>设置淡出结束后的回调。赋空值时取消本次通知。</summary>
        protected UnityAction HideCallBack
        {
            get => _hideCallback;
            set
            {
                if (_hideCallback == null && value != null)
                    EventBusManager.Instance.Subscribe(_hidden, OnHidden);
                else if (_hideCallback != null && value == null)
                    EventBusManager.Instance.Unsubscribe(_hidden, OnHidden);

                _hideCallback = value;
            }
        }

        protected virtual void Awake()
        {
            canvasGroup = this.GetComponent<CanvasGroup>();
            if(canvasGroup == null)
                canvasGroup = this.gameObject.AddComponent<CanvasGroup>();
        }

        protected virtual void Start()
        {
            Init();
        }

        protected virtual void Update()
        {
            if(isShow && canvasGroup.alpha != 1)
            {
                canvasGroup.alpha += Time.deltaTime * alphaSpeed;
                if(canvasGroup.alpha >= 1)
                    canvasGroup.alpha = 1;
            }
            if(!isShow)
            {
                canvasGroup.alpha -= Time.deltaTime * alphaSpeed;
                if(canvasGroup.alpha <= 0)
                {
                    canvasGroup.alpha = 0;
                    // 先解除这次订阅，再把淡出完成交给调用方处理。
                    if (_hideCallback != null)
                        EventBusManager.Instance.PublishOnce(_hidden, this);
                }
            }
        }

        /// <summary>销毁面板时取消尚未发出的淡出通知。</summary>
        protected virtual void OnDestroy()
        {
            HideCallBack = null;
        }

        /// <summary>清除本次回调，再通知调用方淡出完成。</summary>
        /// <param name="panel">刚完成淡出的面板。</param>
        private static void OnHidden(BasePanel panel)
        {
            UnityAction callback = panel._hideCallback;
            panel._hideCallback = null;
            callback();
        }

        public abstract void Init();

        public virtual void ShowMe()
        {
            HideCallBack = null;
            isShow = true;
            //先隐藏，慢慢显示
            canvasGroup.alpha = 0;
        }

        public virtual void HideMe(UnityAction ua)
        {
            isShow = false;
            //先显示，慢慢隐藏
            canvasGroup.alpha = 1;
            HideCallBack = ua;
        }
    }
}
