class ServiceMap {
    constructor() {
        this.apiUrl = 'http://localhost:5073';
        this.data = null;
        this.svg = null;
        this.simulation = null;
        this.selectedService = null;
        this.searchFilter = null;
        this.tooltip = d3.select('#tooltip');
        this.infoPanel = d3.select('#infoPanel');

        this.init();
    }

    init() {
        this.setupSVG();
        this.setupEventListeners();
        this.loadData();
    }

    setupSVG() {
        const container = d3.select('#serviceMap');
        const containerNode = container.node();
        const rect = containerNode.getBoundingClientRect();

        this.width = rect.width;
        this.height = rect.height;

        this.svg = container
            .attr('width', this.width)
            .attr('height', this.height);

        // Add zoom behavior
        const zoom = d3.zoom()
            .scaleExtent([0.1, 4])
            .on('zoom', (event) => {
                this.svg.select('.zoom-group')
                    .attr('transform', event.transform);
            });

        this.svg.call(zoom);
        this.zoomBehavior = zoom;

        // Create main group for zooming
        this.svg.append('g').attr('class', 'zoom-group');
    }

    setupEventListeners() {
        d3.select('#refreshBtn').on('click', () => this.loadData());
        d3.select('#resetZoomBtn').on('click', () => this.resetZoom());
        d3.select('#clearSearchBtn').on('click', () => this.clearSearch());

        const apiUrlInput = d3.select('#apiUrlInput');
        apiUrlInput.property('value', this.apiUrl);
        apiUrlInput.on('change', () => {
            this.apiUrl = apiUrlInput.property('value') || 'http://localhost:5073';
        });

        const messageSearchInput = d3.select('#messageSearchInput');
        messageSearchInput.on('input', () => {
            const searchTerm = messageSearchInput.property('value').trim();
            this.filterByMessage(searchTerm);
        });
    }

    async loadData() {
        this.setStatus('Loading data...', 'loading');

        try {
            const response = await fetch(`${this.apiUrl}/api/map`);
            if (!response.ok) {
                throw new Error(`HTTP ${response.status}: ${response.statusText}`);
            }

            this.data = await response.json();
            this.setStatus(`Loaded ${this.data.services.length} services, ${this.data.messageFlows.length} message flows`, 'success');
            this.renderMap();
        } catch (error) {
            console.error('Error loading data:', error);
            this.setStatus(`Error: ${error.message}`, 'error');
        }
    }

    setStatus(message, type = '') {
        const statusDiv = d3.select('#statusDiv');
        statusDiv.text(message)
            .attr('class', `status ${type}`);
    }

    renderMap() {
        if (!this.data) return;

        this.prepareData();
        this.renderServices();
        this.renderMessageFlows();
        this.renderMessagesTable();
        this.startSimulation();
    }

    prepareData() {
        // Create nodes for services
        this.nodes = this.data.services.map(service => ({
            id: service.name,
            name: service.name,
            version: service.version,
            lastReported: service.lastReported,
            incomingRoutes: service.incomingRoutes,
            outgoingEndpoints: service.outgoingEndpoints,
            type: 'service'
        }));

        // Add external service nodes
        const externalServices = new Set();
        this.data.messageFlows.forEach(flow => {
            if (flow.sourceService === 'External') {
                externalServices.add('External');
            }
        });

        externalServices.forEach(serviceName => {
            this.nodes.push({
                id: serviceName,
                name: serviceName,
                type: 'external'
            });
        });

        // Create links from message flows
        this.links = this.data.messageFlows.map(flow => ({
            source: flow.sourceService,
            target: flow.targetService,
            messageType: flow.messageType,
            transport: flow.transport,
            endpointName: flow.endpointName
        }));
    }

    renderServices() {
        const zoomGroup = this.svg.select('.zoom-group');

        // Remove existing elements
        zoomGroup.selectAll('.service-node').remove();

        // Create service nodes
        const nodes = zoomGroup.selectAll('.service-node')
            .data(this.nodes)
            .enter()
            .append('g')
            .attr('class', 'service-node')
            .call(d3.drag()
                .on('start', (event, d) => this.dragStarted(event, d))
                .on('drag', (event, d) => this.dragged(event, d))
                .on('end', (event, d) => this.dragEnded(event, d)));

        // Add circles
        nodes.append('circle')
            .attr('r', d => d.type === 'external' ? 25 : 40)
            .attr('fill', d => this.getServiceColor(d))
            .attr('stroke', '#fff')
            .attr('stroke-width', 2);

        // Add service names with white text and shadow for readability
        nodes.append('text')
            .attr('text-anchor', 'middle')
            .attr('dy', '0.3em')
            .attr('font-size', '14px')
            .attr('font-weight', 'bold')
            .attr('fill', 'white')
            .attr('stroke', '#333')
            .attr('stroke-width', '0.5px')
            .attr('font-family', 'Arial, sans-serif')
            .text(d => d.name === 'External' ? 'Unknown' : d.name);

        // Add event listeners
        nodes
            .on('mouseover', (event, d) => this.showServiceTooltip(event, d))
            .on('mouseout', () => this.hideTooltip())
            .on('click', (event, d) => this.showServiceDetails(d));

        this.nodeElements = nodes;
    }

    renderMessageFlows() {
        const zoomGroup = this.svg.select('.zoom-group');

        // Remove existing elements
        zoomGroup.selectAll('.message-flow').remove();
        zoomGroup.selectAll('defs').remove();

        // Add arrow markers
        const defs = zoomGroup.append('defs');

        const marker = defs.append('marker')
            .attr('id', 'arrowhead')
            .attr('viewBox', '0 -5 10 10')
            .attr('refX', 8)
            .attr('refY', 0)
            .attr('markerWidth', 6)
            .attr('markerHeight', 6)
            .attr('orient', 'auto');

        marker.append('path')
            .attr('d', 'M0,-5L10,0L0,5')
            .attr('fill', '#666');

        // Create message flow lines
        const links = zoomGroup.selectAll('.message-flow')
            .data(this.links)
            .enter()
            .append('line')
            .attr('class', 'message-flow')
            .attr('stroke', d => this.getTransportColor(d.transport))
            .attr('stroke-width', 2)
            .attr('marker-end', 'url(#arrowhead)');

        // Add event listeners
        links
            .on('mouseover', (event, d) => this.showFlowTooltip(event, d))
            .on('mouseout', () => this.hideTooltip())
            .on('click', (event, d) => this.showFlowDetails(d));

        this.linkElements = links;
    }

    startSimulation() {
        this.simulation = d3.forceSimulation(this.nodes)
            .force('link', d3.forceLink(this.links)
                .id(d => d.id)
                .distance(150)
                .strength(0.1))
            .force('charge', d3.forceManyBody()
                .strength(-800))
            .force('center', d3.forceCenter(this.width / 2, this.height / 2))
            .force('collision', d3.forceCollide()
                .radius(d => d.type === 'external' ? 30 : 50));

        this.simulation.on('tick', () => {
            this.linkElements
                .attr('x1', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const sourceRadius = d.source.type === 'external' ? 25 : 40;
                    return d.source.x + (dx * sourceRadius / distance);
                })
                .attr('y1', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const sourceRadius = d.source.type === 'external' ? 25 : 40;
                    return d.source.y + (dy * sourceRadius / distance);
                })
                .attr('x2', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const targetRadius = d.target.type === 'external' ? 25 : 40;
                    return d.target.x - (dx * targetRadius / distance);
                })
                .attr('y2', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const targetRadius = d.target.type === 'external' ? 25 : 40;
                    return d.target.y - (dy * targetRadius / distance);
                });

            this.nodeElements
                .attr('transform', d => `translate(${d.x},${d.y})`);
        });
    }

    getServiceColor(service) {
        if (service.type === 'external') return '#feca57';
        return '#4a90e2';
    }

    getTransportColor(transport) {
        const colors = {
            'Azure Service Bus': '#ff6b6b',
            'TCP': '#4ecdc4',
            'Local': '#45b7d1',
            'Database': '#96ceb4',
            'Unknown': '#95a5a6'
        };
        return colors[transport] || colors['Unknown'];
    }

    showServiceTooltip(event, service) {
        let content = `<strong>${service.name}</strong><br>`;

        if (service.type !== 'external') {
            content += `Version: ${service.version}<br>`;
            content += `Last Reported: ${new Date(service.lastReported).toLocaleString()}<br>`;
            content += `Incoming Routes: ${service.incomingRoutes.length}<br>`;
            content += `Outgoing Endpoints: ${service.outgoingEndpoints.length}`;
        } else {
            content += `Type: External Service`;
        }

        this.showTooltip(event, content);
    }

    showFlowTooltip(event, flow) {
        const content = `<strong>Message Flow</strong><br>
            Message: ${flow.messageType}<br>
            From: ${flow.source}<br>
            To: ${flow.target}<br>
            Transport: ${flow.transport}<br>
            Endpoint: ${flow.endpointName}`;

        this.showTooltip(event, content);
    }

    showTooltip(event, content) {
        this.tooltip
            .style('opacity', 1)
            .html(content)
            .style('left', (event.pageX + 10) + 'px')
            .style('top', (event.pageY - 10) + 'px');
    }

    hideTooltip() {
        this.tooltip.style('opacity', 0);
    }

    showServiceDetails(service) {
        // Set selected service for table filtering
        this.selectedService = service.name;

        let content = `<strong>${service.name}</strong><br>`;

        if (service.type !== 'external') {
            content += `Version: ${service.version}<br>`;
            content += `Last Reported: ${new Date(service.lastReported).toLocaleString()}<br><br>`;

            if (service.incomingRoutes.length > 0) {
                content += `<strong>Incoming Routes:</strong><br>`;
                service.incomingRoutes.forEach(route => {
                    content += `• ${route.messageType}<br>`;
                });
                content += `<br>`;
            }

            if (service.outgoingEndpoints.length > 0) {
                content += `<strong>Outgoing Endpoints:</strong><br>`;
                service.outgoingEndpoints.forEach(endpoint => {
                    content += `• ${endpoint.name} (${endpoint.transport})<br>`;
                });
            }
        } else {
            content += `Type: External Service<br>`;
            content += `This represents services outside the current monitoring scope.`;
        }

        content += `<br><br><em>Table below now shows messages for ${service.name} only. <a href="#" onclick="serviceMap.clearServiceFilter()" style="color: #2196F3; text-decoration: none;">Show all messages</a></em>`;

        this.infoPanel.html(content);

        // Refresh the table to show filtered messages
        this.renderMessagesTable();

        // Highlight the selected service node
        this.highlightSelectedService();
    }

    showFlowDetails(flow) {
        const content = `<strong>Message Flow Details</strong><br>
            <strong>Message Type:</strong> ${flow.messageType}<br>
            <strong>Source:</strong> ${flow.source}<br>
            <strong>Target:</strong> ${flow.target}<br>
            <strong>Transport:</strong> ${flow.transport}<br>
            <strong>Endpoint:</strong> ${flow.endpointName}<br><br>
            <em>Click on services for more details</em>`;

        this.infoPanel.html(content);
    }

    renderMessagesTable() {
        const tableBody = d3.select('#messagesTableBody');

        // Clear existing rows
        tableBody.selectAll('tr').remove();

        let dataToShow = [];

        if (this.selectedService) {
            // When a service is selected, show its specific inbound and outbound messages
            const selectedServiceData = this.data.services.find(s => s.name === this.selectedService);
            if (selectedServiceData) {
                // Combine inbound and outbound messages for the selected service
                dataToShow = [
                    ...selectedServiceData.inboundMessages || [],
                    ...selectedServiceData.outboundMessages || []
                ];
            }
        } else {
            // When no service is selected, show all message flows
            dataToShow = this.data.messageFlows || [];
        }

        // Debug: Log the first message to see what data we have
        if (dataToShow && dataToShow.length > 0) {
            console.log('First message:', dataToShow[0]);
        }

        // Add rows for each message
        const rows = tableBody.selectAll('tr')
            .data(dataToShow)
            .enter()
            .append('tr');

        // Message Type column
        rows.append('td')
            .append('div')
            .attr('class', 'message-type')
            .text(d => d.messageType || d.MessageType);

        // Source Service column
        rows.append('td')
            .text(d => d.sourceService || d.SourceService);

        // Target Service column
        rows.append('td')
            .text(d => d.targetService || d.TargetService);

        // Direction column with badge
        rows.append('td')
            .append('span')
            .attr('class', d => `direction-badge ${(d.direction || d.Direction)?.toLowerCase() || 'unknown'}`)
            .text(d => d.direction || d.Direction || 'Unknown');

        // Transport column with badge
        rows.append('td')
            .append('span')
            .attr('class', d => `transport-badge ${this.getTransportClass(d.transport || d.Transport)}`)
            .text(d => d.transport || d.Transport);

        // Endpoint column
        rows.append('td')
            .style('font-family', 'monospace')
            .style('font-size', '12px')
            .text(d => d.endpointName || d.EndpointName);

        // Add click handler to rows
        rows
            .style('cursor', 'pointer')
            .on('click', (event, d) => this.showFlowDetails(d))
            .on('mouseover', function() {
                d3.select(this).style('background-color', '#e3f2fd');
            })
            .on('mouseout', function() {
                d3.select(this).style('background-color', null);
            });
    }

    getTransportClass(transport) {
        const classMap = {
            'Azure Service Bus': 'azure-service-bus',
            'TCP': 'tcp',
            'Local': 'local',
            'Database': 'database',
            'External': 'external',
            'Unknown': 'unknown'
        };
        return classMap[transport] || 'unknown';
    }

    resetZoom() {
        this.svg.transition()
            .duration(750)
            .call(this.zoomBehavior.transform, d3.zoomIdentity);
    }

    dragStarted(event, d) {
        if (!event.active) this.simulation.alphaTarget(0.3).restart();
        d.fx = d.x;
        d.fy = d.y;
    }

    dragged(event, d) {
        d.fx = event.x;
        d.fy = event.y;
    }

    dragEnded(event, d) {
        if (!event.active) this.simulation.alphaTarget(0);
        d.fx = null;
        d.fy = null;
    }

    clearServiceFilter() {
        this.selectedService = null;
        this.renderMessagesTable();
        this.highlightSelectedService();
        this.infoPanel.html('<em>Click on a service to view its details and messages</em>');
    }

    highlightSelectedService() {
        // Reset all service node styles
        if (this.nodeElements) {
            this.nodeElements
                .style('stroke', d => d.type === 'external' ? '#666' : '#2196F3')
                .style('stroke-width', 2);

            // Highlight selected service
            if (this.selectedService) {
                this.nodeElements
                    .filter(d => d.name === this.selectedService)
                    .style('stroke', '#ff5722')
                    .style('stroke-width', 4);
            }
        }
    }

    filterByMessage(searchTerm) {
        if (!this.data) return;

        this.searchFilter = searchTerm.toLowerCase();

        if (!searchTerm) {
            this.clearSearch();
            return;
        }

        // Find all services that send or receive this message type
        const relevantServices = new Set();
        const relevantFlows = [];

        this.data.messageFlows.forEach(flow => {
            if (flow.messageType.toLowerCase().includes(this.searchFilter)) {
                relevantServices.add(flow.sourceService);
                relevantServices.add(flow.targetService);
                relevantFlows.push(flow);
            }
        });

        // Filter nodes to only show relevant services
        const filteredNodes = this.nodes.filter(node =>
            relevantServices.has(node.name) || node.type === 'external'
        );

        // Filter links to only show relevant message flows
        const filteredLinks = this.links.filter(link =>
            link.messageType.toLowerCase().includes(this.searchFilter)
        );

        // Update visualization with filtered data
        this.updateVisualizationWithFilter(filteredNodes, filteredLinks);

        // Update info panel
        this.infoPanel.html(`
            <strong>Search Results for "${searchTerm}"</strong><br>
            Found ${relevantFlows.length} message flows<br>
            Involving ${relevantServices.size} services<br><br>
            <em><a href="#" onclick="serviceMap.clearSearch()" style="color: #2196F3; text-decoration: none;">Clear search</a></em>
        `);

        // Update messages table to show only filtered flows
        this.renderFilteredMessagesTable(relevantFlows);
    }

    clearSearch() {
        this.searchFilter = null;
        d3.select('#messageSearchInput').property('value', '');

        if (this.data) {
            this.updateVisualizationWithFilter(this.nodes, this.links);
            this.infoPanel.html('<strong>Click on services or message flows for details</strong><br>Drag to pan • Scroll to zoom');
            this.renderMessagesTable();
        }
    }

    updateVisualizationWithFilter(filteredNodes, filteredLinks) {
        // Stop current simulation
        if (this.simulation) {
            this.simulation.stop();
        }

        // Update data references
        const currentNodes = filteredNodes;
        const currentLinks = filteredLinks;

        // Clear existing elements
        this.svg.select('.zoom-group').selectAll('*').remove();

        // Recreate visualization with filtered data
        this.renderServicesWithData(currentNodes);
        this.renderMessageFlowsWithData(currentLinks);
        this.startSimulationWithData(currentNodes, currentLinks);
    }

    renderServicesWithData(nodeData) {
        const zoomGroup = this.svg.select('.zoom-group');

        const nodes = zoomGroup.selectAll('.service-node')
            .data(nodeData)
            .enter()
            .append('g')
            .attr('class', 'service-node')
            .call(d3.drag()
                .on('start', (event, d) => this.dragStarted(event, d))
                .on('drag', (event, d) => this.dragged(event, d))
                .on('end', (event, d) => this.dragEnded(event, d)));

        nodes.append('circle')
            .attr('r', d => d.type === 'external' ? 25 : 40)
            .attr('fill', d => this.getServiceColor(d))
            .attr('stroke', '#fff')
            .attr('stroke-width', 2);

        nodes.append('text')
            .attr('text-anchor', 'middle')
            .attr('dy', '0.3em')
            .attr('font-size', '14px')
            .attr('font-weight', 'bold')
            .attr('fill', 'white')
            .attr('stroke', '#333')
            .attr('stroke-width', '0.5px')
            .attr('font-family', 'Arial, sans-serif')
            .text(d => d.name === 'External' ? 'Unknown' : d.name);

        nodes
            .on('mouseover', (event, d) => this.showServiceTooltip(event, d))
            .on('mouseout', () => this.hideTooltip())
            .on('click', (event, d) => this.showServiceDetails(d));

        this.nodeElements = nodes;
    }

    renderMessageFlowsWithData(linkData) {
        const zoomGroup = this.svg.select('.zoom-group');

        // Add arrow markers if not already present
        let defs = zoomGroup.select('defs');
        if (defs.empty()) {
            defs = zoomGroup.append('defs');
            const marker = defs.append('marker')
                .attr('id', 'arrowhead')
                .attr('viewBox', '0 -5 10 10')
                .attr('refX', 8)
                .attr('refY', 0)
                .attr('markerWidth', 6)
                .attr('markerHeight', 6)
                .attr('orient', 'auto');

            marker.append('path')
                .attr('d', 'M0,-5L10,0L0,5')
                .attr('fill', '#666');
        }

        const links = zoomGroup.selectAll('.message-flow')
            .data(linkData)
            .enter()
            .append('line')
            .attr('class', 'message-flow')
            .attr('stroke', d => this.getTransportColor(d.transport))
            .attr('stroke-width', 2)
            .attr('marker-end', 'url(#arrowhead)');

        links
            .on('mouseover', (event, d) => this.showFlowTooltip(event, d))
            .on('mouseout', () => this.hideTooltip())
            .on('click', (event, d) => this.showFlowDetails(d));

        this.linkElements = links;
    }

    startSimulationWithData(nodeData, linkData) {
        this.simulation = d3.forceSimulation(nodeData)
            .force('link', d3.forceLink(linkData)
                .id(d => d.id)
                .distance(150)
                .strength(0.1))
            .force('charge', d3.forceManyBody()
                .strength(-800))
            .force('center', d3.forceCenter(this.width / 2, this.height / 2))
            .force('collision', d3.forceCollide()
                .radius(d => d.type === 'external' ? 30 : 50));

        this.simulation.on('tick', () => {
            this.linkElements
                .attr('x1', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const sourceRadius = d.source.type === 'external' ? 25 : 40;
                    return d.source.x + (dx * sourceRadius / distance);
                })
                .attr('y1', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const sourceRadius = d.source.type === 'external' ? 25 : 40;
                    return d.source.y + (dy * sourceRadius / distance);
                })
                .attr('x2', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const targetRadius = d.target.type === 'external' ? 25 : 40;
                    return d.target.x - (dx * targetRadius / distance);
                })
                .attr('y2', d => {
                    const dx = d.target.x - d.source.x;
                    const dy = d.target.y - d.source.y;
                    const distance = Math.sqrt(dx * dx + dy * dy);
                    const targetRadius = d.target.type === 'external' ? 25 : 40;
                    return d.target.y - (dy * targetRadius / distance);
                });

            this.nodeElements
                .attr('transform', d => `translate(${d.x},${d.y})`);
        });
    }

    renderFilteredMessagesTable(filteredFlows) {
        const tableBody = d3.select('#messagesTableBody');
        tableBody.selectAll('tr').remove();

        const rows = tableBody.selectAll('tr')
            .data(filteredFlows)
            .enter()
            .append('tr');

        rows.append('td')
            .append('div')
            .attr('class', 'message-type')
            .text(d => d.messageType);

        rows.append('td')
            .text(d => d.sourceService);

        rows.append('td')
            .text(d => d.targetService);

        rows.append('td')
            .append('span')
            .attr('class', d => `direction-badge ${d.direction?.toLowerCase() || 'unknown'}`)
            .text(d => d.direction || 'Unknown');

        rows.append('td')
            .append('span')
            .attr('class', d => `transport-badge ${this.getTransportClass(d.transport)}`)
            .text(d => d.transport);

        rows.append('td')
            .style('font-family', 'monospace')
            .style('font-size', '12px')
            .text(d => d.endpointName);

        rows
            .style('cursor', 'pointer')
            .on('click', (event, d) => this.showFlowDetails(d))
            .on('mouseover', function() {
                d3.select(this).style('background-color', '#e3f2fd');
            })
            .on('mouseout', function() {
                d3.select(this).style('background-color', null);
            });
    }
}

// Initialize the service map when the page loads
let serviceMap;
document.addEventListener('DOMContentLoaded', () => {
    serviceMap = new ServiceMap();
});