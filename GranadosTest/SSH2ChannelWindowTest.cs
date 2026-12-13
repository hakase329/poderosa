// Copyright 2026 The Poderosa Project.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

#if UNITTEST
using Granados.IO;
using Granados.IO.SSH2;
using Granados.SSH2;
using Granados.Util;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Granados.SSH2 {

    /// <summary>
    /// Tests about the window size of the server. (RFC 4254 5.2)
    /// </summary>
    [TestFixture]
    public class SSH2ChannelWindowTest {

        private class PacketRecorder : IPacketSender<SSH2Packet> {
            public readonly List<Tuple<SSH2PacketType, int>> Packets = new List<Tuple<SSH2PacketType, int>>();

            public void Send(SSH2Packet packet) {
                // payload: message type (1) + recipient channel (4) + data length (4) + data
                SSH2PacketType type = packet.GetPacketType();
                int dataLength = (type == SSH2PacketType.SSH_MSG_CHANNEL_DATA) ? packet.GetPayloadSize() - 9 : 0;
                Packets.Add(Tuple.Create(type, dataLength));
                // the packet object must be released as the real sender does
                packet.Recycle();
            }

            public int DataBytes {
                get {
                    return Packets.Where(p => p.Item1 == SSH2PacketType.SSH_MSG_CHANNEL_DATA).Sum(p => p.Item2);
                }
            }

            public List<SSH2PacketType> Types {
                get {
                    return Packets.Select(p => p.Item1).ToList();
                }
            }
        }

        private PacketRecorder _recorder;

        private SSH2ChannelBase CreateChannel(uint serverWindowSize, uint serverMaxPacketSize) {
            _recorder = new PacketRecorder();
            var param = new SSHConnectionParameter("localhost", 22, SSHProtocol.SSH2, AuthenticationType.Password, "user", "pass");
            var channel = new SSH2ChannelBase(
                            new SSHTimeouts(), _recorder, param, new SSHProtocolEventManager(null),
                            1, 2, ChannelType.Session, "session", serverWindowSize, serverMaxPacketSize);
            channel.SendOpenConfirmation();
            _recorder.Packets.Clear();
            return channel;
        }

        private static DataFragment Bytes(int length) {
            return new DataFragment(new byte[length], 0, length);
        }

        private static void AdjustWindow(SSH2ChannelBase channel, uint bytesToAdd) {
            byte[] data = new byte[] {
                (byte)(bytesToAdd >> 24), (byte)(bytesToAdd >> 16), (byte)(bytesToAdd >> 8), (byte)bytesToAdd
            };
            channel.ProcessPacket(SSH2PacketType.SSH_MSG_CHANNEL_WINDOW_ADJUST, new DataFragment(data, 0, data.Length));
        }

        [Test]
        public void SendWithinWindow() {
            var channel = CreateChannel(100000, 32768);
            channel.Send(Bytes(70000));
            Assert.AreEqual(70000, _recorder.DataBytes);
            Assert.IsTrue(_recorder.Packets.All(p => p.Item2 <= 32768 - 9));
        }

        [Test]
        public void DataBeyondWindowIsKeptUntilAdjusted() {
            var channel = CreateChannel(1000, 32768);
            channel.Send(Bytes(2500));
            Assert.AreEqual(1000, _recorder.DataBytes);

            channel.Send(Bytes(100));
            Assert.AreEqual(1000, _recorder.DataBytes, "data must be queued after the pending data");

            AdjustWindow(channel, 1000);
            Assert.AreEqual(2000, _recorder.DataBytes);

            AdjustWindow(channel, 5000);
            Assert.AreEqual(2600, _recorder.DataBytes);

            // window is left
            channel.Send(Bytes(10));
            Assert.AreEqual(2610, _recorder.DataBytes);
        }

        [Test]
        public void EOFIsSentAfterPendingData() {
            var channel = CreateChannel(10, 32768);
            channel.Send(Bytes(30));
            channel.SendEOF();
            Assert.AreEqual(new[] { SSH2PacketType.SSH_MSG_CHANNEL_DATA }, _recorder.Types);

            AdjustWindow(channel, 100);
            Assert.AreEqual(30, _recorder.DataBytes);
            Assert.AreEqual(SSH2PacketType.SSH_MSG_CHANNEL_EOF, _recorder.Types.Last());
        }

        [Test]
        public void CloseIsSentAfterPendingData() {
            var channel = CreateChannel(10, 32768);
            channel.Send(Bytes(30));
            channel.Close();
            Assert.IsFalse(_recorder.Types.Contains(SSH2PacketType.SSH_MSG_CHANNEL_CLOSE));

            AdjustWindow(channel, 100);
            Assert.AreEqual(30, _recorder.DataBytes);
            Assert.AreEqual(SSH2PacketType.SSH_MSG_CHANNEL_CLOSE, _recorder.Types.Last());
        }

        [Test]
        public void ZeroWindow() {
            var channel = CreateChannel(0, 32768);
            channel.Send(Bytes(5));
            Assert.AreEqual(0, _recorder.Packets.Count);
            AdjustWindow(channel, 5);
            Assert.AreEqual(5, _recorder.DataBytes);
        }
    }
}
#endif
