import { Routes, Route } from 'react-router-dom';
import { Box } from '@mui/material';
import Layout from './components/Layout';
import PrivateRoute from './components/PrivateRoute';
import Dashboard from './pages/Dashboard';
import Login from './pages/Login';
import Workstations from './pages/Workstations';
import WorkstationDetail from './pages/WorkstationDetail';
import Devices from './pages/Devices';
import Incidents from './pages/Incidents';
import Map from './pages/Map';
import RemoteSessions from './pages/RemoteSessions';
import AuditLogs from './pages/AuditLogs';

function App() {
  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', minHeight: '100vh' }}>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route
          path="/"
          element={
            <PrivateRoute>
              <Layout />
            </PrivateRoute>
          }
        >
          <Route index element={<Dashboard />} />
          <Route path="workstations" element={<Workstations />} />
          <Route path="workstations/:id" element={<WorkstationDetail />} />
          <Route path="devices" element={<Devices />} />
          <Route path="incidents" element={<Incidents />} />
          <Route path="map" element={<Map />} />
          <Route path="remote-sessions" element={<RemoteSessions />} />
          <Route path="audit-logs" element={<AuditLogs />} />
        </Route>
      </Routes>
    </Box>
  );
}

export default App;
