namespace BlockLeague.Game
{
    /// <summary>Orthographic size that shows the board at the wanted width share and never less than a minimum height.</summary>
    public static class CameraFit
    {
        public static float OrthoSize(float aspect, float boardWidth, float boardShare, float minVisibleHeight)
        {
            float widthBound = boardWidth / boardShare / aspect / 2f;
            float heightBound = minVisibleHeight / 2f;
            return widthBound > heightBound ? widthBound : heightBound;
        }
    }
}
