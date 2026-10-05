using ReactiveUI.Fody.Helpers;
using S7SvrSim.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace S7Svr.Simulator.ViewModels
{
    /// <summary>
    /// S7 Server 的配置
    /// </summary>
    public class ConfigSnap7ServerVM : ReactiveObject
    {
        protected bool registCommand = true;

        /// <summary>
        /// IP Address
        /// </summary>
        [Reactive]
        public string IpAddress { get; set; } = "127.0.0.1";

        private PlcModel plcModel = PlcModel.S71200;
        public PlcModel PlcModel
        {
            get => plcModel;
            set => this.RaiseAndSetIfChanged(ref plcModel, value);
        }

        public IReadOnlyList<KeyValuePair<PlcModel, string>> PlcModels { get; } = new[]
        {
            new KeyValuePair<PlcModel, string>(PlcModel.S71200, "S7-1200"),
            new KeyValuePair<PlcModel, string>(PlcModel.S7200Smart, "S7-200 SMART"),
        };

        public string StringFormatDescription => PlcModel == PlcModel.S7200Smart
            ? "STRING: [当前长度][内容]，长度头 1 字节，内容最多 254 字节"
            : "STRING: [最大长度][当前长度][内容]，长度头 2 字节，内容最多 254 字节";

        /// <summary>
        /// Minimum S7 response delay, in milliseconds.
        /// </summary>
        [Reactive]
        public int MinResponseDelayMs { get; set; }

        /// <summary>
        /// Maximum S7 response delay, in milliseconds.
        /// </summary>
        [Reactive]
        public int MaxResponseDelayMs { get; set; }

        /// <summary>
        /// DB Configs
        /// </summary>
        public virtual ObservableCollection<AreaConfigVM> AreaConfigs { get; } = new ObservableCollection<AreaConfigVM>();

        public ReactiveCommand<Unit, Unit> CmdAddArea { get; }
        public ReactiveCommand<AreaConfigVM, Unit> CmdRemoveArea { get; }

        public ConfigSnap7ServerVM()
        {
            this.WhenAnyValue(vm => vm.PlcModel).Subscribe(_ => this.RaisePropertyChanged(nameof(StringFormatDescription)));
            this.CmdAddArea = ReactiveCommand.Create<Unit>(_ => AreaConfigs.Add(new AreaConfigVM()));
            this.CmdRemoveArea = ReactiveCommand.Create<AreaConfigVM>(area => AreaConfigs.Remove(area));
        }

        public ConfigSnap7ServerVM(ISaveNotifier saveNotifier) : this()
        {
            this.WhenAnyValue(vm => vm.IpAddress).Subscribe(_ => saveNotifier.NotifyNeedSave());
            this.WhenAnyValue(vm => vm.PlcModel).Subscribe(_ => saveNotifier.NotifyNeedSave());
            this.WhenAnyValue(vm => vm.MinResponseDelayMs).Subscribe(_ => saveNotifier.NotifyNeedSave());
            this.WhenAnyValue(vm => vm.MaxResponseDelayMs).Subscribe(_ => saveNotifier.NotifyNeedSave());
            AreaConfigs.CollectionChanged += (_, _) => saveNotifier.NotifyNeedSave();
        }

        internal void SetIpAddress(object value)
        {
            IpAddress = (string)value;
            this.RaisePropertyChanged(nameof(IpAddress));
        }

        internal void SetResponseDelay(int minMs, int maxMs)
        {
            MinResponseDelayMs = Math.Max(0, minMs);
            MaxResponseDelayMs = Math.Max(MinResponseDelayMs, maxMs);
            this.RaisePropertyChanged(nameof(MinResponseDelayMs));
            this.RaisePropertyChanged(nameof(MaxResponseDelayMs));
        }
    }
}
