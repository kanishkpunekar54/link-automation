using Live.Helper;
using Live.Tests;
using Microsoft.Playwright;
using System.Threading.Tasks;

namespace Live
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            //await Assist.RunAsync();

            await GTP.RunAsync();

        }
    }
}
