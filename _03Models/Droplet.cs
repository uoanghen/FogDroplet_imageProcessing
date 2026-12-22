namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 单个雾滴
    /// </summary>
    public class Droplet
    {
        /// <summary>
        /// 编号，从 1 开始
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// 中心点 X 坐标，单位：像素
        /// </summary>
        public double CenterX { get; set; }

        /// <summary>
        /// 中心点 Y 坐标，单位：像素
        /// </summary>
        public double CenterY { get; set; }

        /// <summary>
        /// 面积，单位：像素²
        /// </summary>
        public double AreaPx { get; set; }

        /// <summary>
        /// 等效直径，单位：像素
        /// </summary>
        public double DiameterPx { get; set; }

        /// <summary>
        /// 等效直径，单位：微米（μm）
        /// </summary>
        public double DiameterUm { get; set; }
    }
}