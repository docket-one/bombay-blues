using System;
using UnityEngine;

namespace BombayBlues.Platform
{
    public interface IVisualMedia : IDisposable
    {
        void Pick(bool live);
        // The hall to draw round a shared app (LiveHall), before Pick(true). Null forgets it.
        void Hall(byte[] packed);
        string Status { get; }
        bool Read(ref Texture2D texture);
        void Stop();
        int DepthState { get; }
        void Estimate(byte[] rgba, bool reset);
        void Receive(Texture2D map);
        void CloseDepth();
    }

    public static class VisualMedia
    {
        public static Func<IVisualMedia> Create;
    }
}
