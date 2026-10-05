using Microsoft.Extensions.DependencyInjection;
using S7SvrSim.Services.Settings;
using S7Svr.Simulator.ViewModels;
using S7SvrSim.Services;
using Splat;
using S7SvrSim.ViewModels;
using System;
using System.Linq;
using System.Reflection;

namespace S7SvrSim.S7Signal
{
    public class AddressUsedAttrCalc<T> : IAddressUsedCalc<T>
        where T : SignalBase
    {
        private readonly AddressUsedAttribute attr;

        public AddressUsedAttrCalc()
        {
            attr = typeof(T).GetCustomAttribute<AddressUsedAttribute>();
        }

        public IAddressUsed CalcAddressUsed(T signal)
        {
            return new AddressUsed()
            {
                IndexSize = attr.IndexSize,
                OffsetSize = attr.OffsetSize,
            };
        }
    }

    public class StringCalc : IAddressUsedCalc<StringSignal>
    {
        private bool UseTenCeiling { get; set; }
        private readonly ConfigSnap7ServerVM config;

        public StringCalc(ISetting<UpdateAddressOptions> setting)
        {
            config = Locator.Current.GetRequiredService<ConfigSnap7ServerVM>();
            setting.Value.Subscribe(options =>
            {
                UseTenCeiling = options.StringUseTenCeiling;
            });
        }

        public IAddressUsed CalcAddressUsed(StringSignal signal)
        {
            var length = PlcStringCodec.StorageSize(config.PlcModel, signal.Length);
            if (UseTenCeiling)
            {
                var remain = length % 10;
                var number = length - remain;
                return new AddressUsed()
                {
                    IndexSize = (number < 0 ? 0 : number) + (remain != 0 ? 10 : 0),
                };
            }
            else
            {
                return new AddressUsed()
                {
                    IndexSize = length,
                };
            }
        }
    }

    public class HoldingCalc : IAddressUsedCalc<HoldingSignal>
    {
        public IAddressUsed CalcAddressUsed(HoldingSignal signal) =>
            new AddressUsed()
            {
                IndexSize = signal.Length
            };
    }

    public static class AddressUsedCalcExtensions
    {
        public static IServiceCollection AddAddressUsedCalc(this IServiceCollection services)
        {
            var signalTypes = from ty in typeof(SignalWatchVM).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.IsSubclassOf(typeof(SignalBase)))
                              let attr = ty.GetCustomAttribute<AddressUsedAttribute>()
                              where attr != null
                              select ty;
            var calcType = typeof(IAddressUsedCalc<>);
            var attrCalcType = typeof(AddressUsedAttrCalc<>);

            foreach (var type in signalTypes)
            {
                var interfaceTy = calcType.MakeGenericType(type);
                var attrCalcTy = attrCalcType.MakeGenericType(type);
                services.AddTransient(interfaceTy, attrCalcTy);
            }

            services.AddTransient<IAddressUsedCalc<StringSignal>, StringCalc>();
            services.AddTransient<IAddressUsedCalc<HoldingSignal>, HoldingCalc>();

            return services;
        }
    }
}
